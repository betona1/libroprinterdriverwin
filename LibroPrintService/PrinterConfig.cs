namespace LibroPrinterService;

/// <summary>
/// appsettings.json의 Printer 섹션에 매핑되는 설정 모델.
/// </summary>
public class PrinterConfig
{
    /// <summary>Windows에 등록된 프린터 이름</summary>
    public string Name { get; set; } = "Libro 프린터 (80mm)";

    /// <summary>연결 방식: Serial, Network, Usb</summary>
    public string ConnectionType { get; set; } = "Network";

    public SerialConfig Serial { get; set; } = new();
    public NetworkConfig Network { get; set; } = new();
    public PaperConfig Paper { get; set; } = new();

    /// <summary>커팅 모드: FullCut, PartialCut, NoCut</summary>
    public string CutMode { get; set; } = "FullCut";

    /// <summary>커팅 전 피드 줄 수</summary>
    public int FeedLinesBeforeCut { get; set; } = 3;

    /// <summary>하단 빈 영역 자동 제거</summary>
    public bool TrimBottomWhitespace { get; set; } = true;

    /// <summary>하단 여백 도트 수 (빈 영역 제거 시 남길 양)</summary>
    public int BottomMarginDots { get; set; } = 40;

    /// <summary>디더링 방법: Threshold, FloydSteinberg</summary>
    public string DitherMethod { get; set; } = "Threshold";

    /// <summary>흑백 임계값 (0~255)</summary>
    public int Threshold { get; set; } = 128;
}

public class SerialConfig
{
    public string PortName { get; set; } = "COM3";
    public int BaudRate { get; set; } = 115200;
    public int DataBits { get; set; } = 8;
    public string Parity { get; set; } = "None";
    public string StopBits { get; set; } = "One";
}

public class NetworkConfig
{
    public string Host { get; set; } = "192.168.219.209";
    public int Port { get; set; } = 9100;
}

public class PaperConfig
{
    /// <summary>용지 폭 (mm)</summary>
    public int WidthMm { get; set; } = 80;

    /// <summary>인쇄 가능 폭 (mm)</summary>
    public int PrintableWidthMm { get; set; } = 72;

    /// <summary>해상도 (DPI)</summary>
    public int Dpi { get; set; } = 203;

    /// <summary>인쇄 가능 도트 수 (72mm × 8dots/mm = 576)</summary>
    public int PrintableWidthDots { get; set; } = 576;

    /// <summary>래스터 1라인 바이트 수 (576/8 = 72)</summary>
    public int RasterLineBytes { get; set; } = 72;
}
