using System.IO.Ports;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace LibroPrinterService;

/// <summary>
/// 감열지 프린터와의 통신을 담당한다.
/// Serial(COM), TCP/IP, USB, RAW(Spooler) 방식을 지원한다.
/// </summary>
public class PrinterConnection : IDisposable
{
    private readonly ILogger<PrinterConnection> _logger;
    private readonly PrinterConfig _config;

    private SerialPort? _serialPort;
    private TcpClient? _tcpClient;
    private NetworkStream? _networkStream;
    private Stream? _outputStream;

    private bool _connected;

    public PrinterConnection(PrinterConfig config, ILogger<PrinterConnection> logger)
    {
        _config = config;
        _logger = logger;
    }

    // ==================== 연결 관리 ====================

    /// <summary>설정에 따라 프린터에 연결한다.</summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        switch (_config.ConnectionType?.ToLower())
        {
            case "serial":
                ConnectSerial();
                break;
            case "network":
            case "tcp":
                await ConnectTcpAsync(ct);
                break;
            case "raw":
                // RAW 방식은 WritePrinter API 사용 — 별도 처리
                break;
            default:
                throw new InvalidOperationException($"Unknown connection type: {_config.ConnectionType}");
        }

        _connected = true;
        _logger.LogInformation("Connected via {Type}", _config.ConnectionType);
    }

    private void ConnectSerial()
    {
        var serial = _config.Serial;
        _serialPort = new SerialPort
        {
            PortName = serial.PortName,
            BaudRate = serial.BaudRate,
            DataBits = serial.DataBits,
            Parity = Enum.Parse<Parity>(serial.Parity),
            StopBits = Enum.Parse<StopBits>(serial.StopBits),
            ReadTimeout = 3000,
            WriteTimeout = 5000
        };

        _serialPort.Open();
        _outputStream = _serialPort.BaseStream;
        _logger.LogDebug("Serial connected: {Port} @ {Baud}", serial.PortName, serial.BaudRate);
    }

    private async Task ConnectTcpAsync(CancellationToken ct)
    {
        var net = _config.Network;
        _tcpClient = new TcpClient();
        await _tcpClient.ConnectAsync(net.Host, net.Port, ct);
        _tcpClient.SendTimeout = 5000;
        _tcpClient.ReceiveTimeout = 3000;
        _networkStream = _tcpClient.GetStream();
        _outputStream = _networkStream;
        _logger.LogDebug("TCP connected: {Host}:{Port}", net.Host, net.Port);
    }

    /// <summary>연결을 종료한다.</summary>
    public void Disconnect()
    {
        _serialPort?.Close();
        _serialPort?.Dispose();
        _networkStream?.Dispose();
        _tcpClient?.Dispose();
        _outputStream = null;
        _connected = false;
        _logger.LogInformation("Disconnected");
    }

    public bool IsConnected => _connected;

    // ==================== 데이터 전송 ====================

    /// <summary>바이트 배열을 프린터에 전송한다.</summary>
    public async Task WriteAsync(byte[] data, CancellationToken ct = default)
    {
        if (!_connected || _outputStream == null)
            throw new InvalidOperationException("Not connected to printer");

        await _outputStream.WriteAsync(data, ct);
        await _outputStream.FlushAsync(ct);
    }

    /// <summary>바이트 배열을 프린터에 전송한다 (동기).</summary>
    public void Write(byte[] data)
    {
        if (!_connected || _outputStream == null)
            throw new InvalidOperationException("Not connected to printer");

        _outputStream.Write(data, 0, data.Length);
        _outputStream.Flush();
    }

    // ==================== 인쇄 헬퍼 ====================

    /// <summary>
    /// ESC/POS 래스터 데이터를 인쇄하고 커팅한다.
    /// </summary>
    /// <param name="rasterData">BitmapToEscPos.Convert() 결과 (헤더 포함)</param>
    /// <param name="cutMode">커팅 모드</param>
    /// <param name="feedLines">커팅 전 피드 줄 수</param>
    public async Task PrintRasterAndCutAsync(
        byte[] rasterData,
        EscPosCommands.CutMode cutMode,
        int feedLines,
        CancellationToken ct = default)
    {
        // 1. 프린터 초기화
        await WriteAsync(EscPosCommands.Init, ct);

        // 2. 래스터 이미지 전송
        await WriteAsync(rasterData, ct);

        // 3. 라인 피드
        if (feedLines > 0)
            await WriteAsync(EscPosCommands.FeedLines(feedLines), ct);

        // 4. 커팅
        var cutCmd = EscPosCommands.GetCutCommand(cutMode);
        if (cutCmd.Length > 0)
            await WriteAsync(cutCmd, ct);

        _logger.LogInformation("Printed {Bytes} bytes, cut mode: {CutMode}", rasterData.Length, cutMode);
    }

    // ==================== RAW 프린터 전송 (winspool.drv) ====================

    /// <summary>
    /// Windows Spooler API를 통해 RAW 데이터를 프린터에 직접 전송한다.
    /// Serial/TCP 연결 없이 Windows에 등록된 프린터 이름으로 전송 가능.
    /// </summary>
    public static bool SendRawToPrinter(string printerName, byte[] data)
    {
        return RawPrinterHelper.SendBytesToPrinter(printerName, data);
    }

    // ==================== IDisposable ====================

    public void Dispose()
    {
        Disconnect();
        GC.SuppressFinalize(this);
    }
}
