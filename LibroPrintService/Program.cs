using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using LibroPrinterService;

// Windows Service로 실행
var builder = Host.CreateApplicationBuilder(args);

// 설정 바인딩
var printerConfig = new PrinterConfig();
builder.Configuration.GetSection("Printer").Bind(printerConfig);
builder.Services.AddSingleton(printerConfig);

// 서비스 등록
builder.Services.AddSingleton<PrintJobWatcher>();
builder.Services.AddHostedService<LibroPrintWorker>();

// Windows Service로 동작
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "LibroPrintService";
});

var host = builder.Build();
host.Run();

/// <summary>
/// Background Worker — 서비스의 메인 루프.
/// Print Spooler 감시를 시작하고 서비스 종료까지 유지한다.
/// </summary>
public class LibroPrintWorker : BackgroundService
{
    private readonly ILogger<LibroPrintWorker> _logger;
    private readonly PrintJobWatcher _watcher;

    public LibroPrintWorker(ILogger<LibroPrintWorker> logger, PrintJobWatcher watcher)
    {
        _logger = logger;
        _watcher = watcher;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("=== LibroPrintService started ===");
        _logger.LogInformation("Monitoring print spooler for thermal printer jobs...");

        // 인쇄 작업 감시 시작
        _watcher.Start(stoppingToken);

        // 서비스 종료 대기
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Service stopping...");
        }

        _watcher.Stop();
        _logger.LogInformation("=== LibroPrintService stopped ===");
    }
}
