using System.Drawing;
using System.Management;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace LibroPrinterService;

/// <summary>
/// Windows Print Spooler의 인쇄 작업을 감시한다.
///
/// 아키텍처:
/// 1. 프린터는 NUL: 포트 + KEEPPRINTEDJOBS로 등록됨
/// 2. 앱에서 인쇄 → Spooler가 EMF 스풀 파일 생성 → NUL:로 출력 (즉시 완료)
/// 3. 이 서비스가 WMI로 인쇄 작업 감지
/// 4. 스풀 파일(EMF)을 읽어 Bitmap으로 변환
/// 5. Bitmap → ESC/POS 래스터 변환
/// 6. TCP로 실제 프린터에 전송
/// 7. 인쇄 작업을 큐에서 삭제
/// </summary>
public class PrintJobWatcher : IDisposable
{
    private readonly ILogger<PrintJobWatcher> _logger;
    private readonly PrinterConfig _config;
    private readonly BitmapToEscPos _converter;

    private ManagementEventWatcher? _wmiWatcher;
    private CancellationTokenSource? _cts;

    // P/Invoke for job management
    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool SetJob(IntPtr hPrinter, int JobId, int Level, IntPtr pJob, int Command);

    private const int JOB_CONTROL_DELETE = 5;
    private const int JOB_CONTROL_PAUSE = 1;

    public PrintJobWatcher(PrinterConfig config, ILogger<PrintJobWatcher> logger)
    {
        _config = config;
        _logger = logger;
        _converter = new BitmapToEscPos(config);
    }

    /// <summary>인쇄 작업 감시를 시작한다.</summary>
    public void Start(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        try
        {
            // WMI 이벤트로 Win32_PrintJob 생성 감시 (1초 간격 폴링)
            var query = new WqlEventQuery(
                "SELECT * FROM __InstanceCreationEvent WITHIN 1 " +
                "WHERE TargetInstance ISA 'Win32_PrintJob'");

            _wmiWatcher = new ManagementEventWatcher(query);
            _wmiWatcher.EventArrived += OnPrintJobCreated;
            _wmiWatcher.Start();

            _logger.LogInformation("Print job watcher started for printer: {Name}", _config.Name);
            _logger.LogInformation("Spool directory: {Dir}", GetSpoolDirectory());
            _logger.LogInformation("Target printer: {Host}:{Port}",
                _config.Network.Host, _config.Network.Port);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start WMI event watcher, falling back to polling");
            StartPollingWatcher(ct);
        }
    }

    /// <summary>WMI 이벤트 콜백: 새 인쇄 작업 감지</summary>
    private void OnPrintJobCreated(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var targetInstance = (ManagementBaseObject)e.NewEvent["TargetInstance"];
            string? document = targetInstance["Document"]?.ToString();
            string? jobName = targetInstance["Name"]?.ToString(); // "PrinterName, JobId" 형식
            string? jobIdStr = targetInstance["JobId"]?.ToString();

            _logger.LogInformation("Print job detected — Name: {Name}, Doc: {Doc}, JobId: {Id}",
                jobName, document, jobIdStr);

            // 우리 프린터 이름과 일치하는지 확인
            if (jobName?.Contains(_config.Name, StringComparison.OrdinalIgnoreCase) == true)
            {
                int jobId = int.TryParse(jobIdStr, out int id) ? id : 0;
                _logger.LogInformation("Intercepting Libro print job: {JobId} - {Doc}", jobId, document);
                Task.Run(() => ProcessPrintJobAsync(jobId, document));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling print job event");
        }
    }

    /// <summary>
    /// 인쇄 작업을 처리한다.
    /// 스풀 파일 → Bitmap → ESC/POS → TCP 전송 → 작업 삭제
    /// </summary>
    private async Task ProcessPrintJobAsync(int jobId, string? document)
    {
        _logger.LogInformation("Processing job {JobId}: {Document}", jobId, document);

        try
        {
            // NUL: 포트이므로 스풀이 빠르게 완료됨. 파일이 기록될 때까지 잠시 대기.
            await Task.Delay(2000, _cts?.Token ?? CancellationToken.None);

            // 스풀 디렉토리에서 SPL 파일 찾기
            string spoolDir = GetSpoolDirectory();
            var splFiles = Directory.GetFiles(spoolDir, "*.SPL")
                .OrderByDescending(File.GetLastWriteTime)
                .ToList();

            if (splFiles.Count == 0)
            {
                _logger.LogWarning("No SPL files found in spool directory for job {JobId}", jobId);
                DeleteJob(jobId);
                return;
            }

            _logger.LogInformation("Found {Count} SPL file(s), processing latest", splFiles.Count);

            // 최신 SPL 파일 처리
            string splFile = splFiles[0];
            var bitmaps = SpoolFileReader.ReadSpoolFile(
                splFile,
                _config.Paper.PrintableWidthDots,
                _config.Paper.Dpi);

            if (bitmaps.Count == 0)
            {
                _logger.LogWarning("Could not extract any pages from SPL file: {File}", splFile);
                DeleteJob(jobId);
                return;
            }

            _logger.LogInformation("Extracted {Count} page(s) from spool file", bitmaps.Count);

            // 각 페이지를 ESC/POS로 변환하여 TCP 전송
            await SendToTcpPrinterAsync(bitmaps);

            // 비트맵 해제
            foreach (var bmp in bitmaps)
                bmp.Dispose();

            _logger.LogInformation("Job {JobId} completed successfully", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process print job {JobId}", jobId);
        }
        finally
        {
            // 처리 완료 후 작업 삭제 (KEEPPRINTEDJOBS이므로 수동 삭제 필요)
            DeleteJob(jobId);
        }
    }

    /// <summary>
    /// Bitmap 목록을 ESC/POS 래스터로 변환하여 TCP로 프린터에 전송한다.
    /// </summary>
    private async Task SendToTcpPrinterAsync(List<Bitmap> bitmaps)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(_config.Network.Host, _config.Network.Port,
            _cts?.Token ?? CancellationToken.None);

        var stream = tcp.GetStream();

        for (int i = 0; i < bitmaps.Count; i++)
        {
            _logger.LogInformation("Sending page {Page}/{Total}...", i + 1, bitmaps.Count);

            // 초기화
            await stream.WriteAsync(EscPosCommands.Init);

            // Bitmap → ESC/POS 래스터
            byte[] rasterData = _converter.Convert(bitmaps[i]);
            await stream.WriteAsync(rasterData);

            _logger.LogInformation("  Raster data: {Bytes} bytes", rasterData.Length);

            // 라인 피드
            if (_config.FeedLinesBeforeCut > 0)
                await stream.WriteAsync(EscPosCommands.FeedLines(_config.FeedLinesBeforeCut));

            // 커팅
            var cutMode = EscPosCommands.ParseCutMode(_config.CutMode);
            var cutCmd = EscPosCommands.GetCutCommand(cutMode);
            if (cutCmd.Length > 0)
                await stream.WriteAsync(cutCmd);
        }

        await stream.FlushAsync();
        _logger.LogInformation("All {Count} page(s) sent to {Host}:{Port}",
            bitmaps.Count, _config.Network.Host, _config.Network.Port);
    }

    /// <summary>프린터 큐에서 인쇄 작업을 삭제한다.</summary>
    private void DeleteJob(int jobId)
    {
        if (jobId <= 0) return;

        try
        {
            if (OpenPrinter(_config.Name, out IntPtr hPrinter, IntPtr.Zero))
            {
                try
                {
                    SetJob(hPrinter, jobId, 0, IntPtr.Zero, JOB_CONTROL_DELETE);
                    _logger.LogDebug("Deleted job {JobId} from queue", jobId);
                }
                finally
                {
                    ClosePrinter(hPrinter);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete job {JobId}", jobId);
        }
    }

    /// <summary>Windows 스풀 디렉토리 경로를 반환한다.</summary>
    private static string GetSpoolDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "spool", "PRINTERS");
    }

    /// <summary>WMI 실패 시 폴링 방식으로 인쇄 큐를 감시한다.</summary>
    private void StartPollingWatcher(CancellationToken ct)
    {
        _logger.LogWarning("Falling back to spool directory polling mode");

        Task.Run(async () =>
        {
            string spoolDir = GetSpoolDirectory();
            var processed = new HashSet<string>();

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var splFiles = Directory.GetFiles(spoolDir, "*.SPL");
                    foreach (var splFile in splFiles)
                    {
                        if (processed.Contains(splFile)) continue;
                        processed.Add(splFile);

                        _logger.LogInformation("Polling: found new SPL file: {File}", splFile);

                        // 파일이 완전히 기록될 때까지 대기
                        await Task.Delay(2000, ct);

                        var bitmaps = SpoolFileReader.ReadSpoolFile(
                            splFile, _config.Paper.PrintableWidthDots, _config.Paper.Dpi);

                        if (bitmaps.Count > 0)
                        {
                            await SendToTcpPrinterAsync(bitmaps);
                            foreach (var bmp in bitmaps)
                                bmp.Dispose();
                        }
                    }

                    // 오래된 항목 정리
                    if (processed.Count > 1000)
                        processed.Clear();

                    await Task.Delay(2000, ct);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Polling error");
                    await Task.Delay(5000, ct);
                }
            }
        }, ct);
    }

    /// <summary>감시를 중지한다.</summary>
    public void Stop()
    {
        _wmiWatcher?.Stop();
        _cts?.Cancel();
        _logger.LogInformation("Print job watcher stopped");
    }

    public void Dispose()
    {
        Stop();
        _wmiWatcher?.Dispose();
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
