namespace LibroPrinterService;

/// <summary>
/// ESC/POS 프로토콜 명령어 상수 및 유틸리티.
/// JY-P1000 내장 3인치(80mm) 감열지 프린터 기준.
/// </summary>
public static class EscPosCommands
{
    // ==================== 기본 명령 ====================

    /// <summary>프린터 초기화 (ESC @)</summary>
    public static readonly byte[] Init = { 0x1B, 0x40 };

    /// <summary>라인 피드 (LF)</summary>
    public static readonly byte[] Lf = { 0x0A };

    /// <summary>n줄 피드 (ESC d n)</summary>
    public static byte[] FeedLines(int n) => new byte[] { 0x1B, 0x64, (byte)n };

    // ==================== 텍스트 정렬 ====================

    /// <summary>좌측 정렬 (ESC a 0)</summary>
    public static readonly byte[] AlignLeft = { 0x1B, 0x61, 0x00 };

    /// <summary>중앙 정렬 (ESC a 1)</summary>
    public static readonly byte[] AlignCenter = { 0x1B, 0x61, 0x01 };

    /// <summary>우측 정렬 (ESC a 2)</summary>
    public static readonly byte[] AlignRight = { 0x1B, 0x61, 0x02 };

    // ==================== 폰트 스타일 ====================

    /// <summary>굵게 ON (ESC E 1)</summary>
    public static readonly byte[] BoldOn = { 0x1B, 0x45, 0x01 };

    /// <summary>굵게 OFF (ESC E 0)</summary>
    public static readonly byte[] BoldOff = { 0x1B, 0x45, 0x00 };

    /// <summary>밑줄 ON (ESC - 1)</summary>
    public static readonly byte[] UnderlineOn = { 0x1B, 0x2D, 0x01 };

    /// <summary>밑줄 OFF (ESC - 0)</summary>
    public static readonly byte[] UnderlineOff = { 0x1B, 0x2D, 0x00 };

    // ==================== 폰트 크기 ====================

    /// <summary>1배 크기</summary>
    public static readonly byte[] FontSize1X = { 0x1D, 0x21, 0x00 };

    /// <summary>2배 크기</summary>
    public static readonly byte[] FontSize2X = { 0x1D, 0x21, 0x11 };

    /// <summary>3배 크기</summary>
    public static readonly byte[] FontSize3X = { 0x1D, 0x21, 0x22 };

    /// <summary>
    /// 폰트 크기 설정 (GS ! n)
    /// </summary>
    /// <param name="widthMultiplier">가로 배율 (1~8)</param>
    /// <param name="heightMultiplier">세로 배율 (1~8)</param>
    public static byte[] FontSize(int widthMultiplier, int heightMultiplier)
    {
        int n = ((widthMultiplier - 1) << 4) | (heightMultiplier - 1);
        return new byte[] { 0x1D, 0x21, (byte)n };
    }

    // ==================== 용지 커팅 ====================

    /// <summary>전체 커팅 (GS V 0)</summary>
    public static readonly byte[] CutFull = { 0x1D, 0x56, 0x00 };

    /// <summary>부분 커팅 (GS V 1)</summary>
    public static readonly byte[] CutPartial = { 0x1D, 0x56, 0x01 };

    /// <summary>
    /// n도트 남기고 부분 커팅 (GS V 66 n)
    /// </summary>
    public static byte[] CutPartialWithFeed(int dotsToLeave) =>
        new byte[] { 0x1D, 0x56, 0x42, (byte)dotsToLeave };

    /// <summary>커팅 모드 열거형</summary>
    public enum CutMode
    {
        FullCut,
        PartialCut,
        NoCut
    }

    /// <summary>커팅 모드에 따른 명령 바이트 반환</summary>
    public static byte[] GetCutCommand(CutMode mode) => mode switch
    {
        CutMode.FullCut => CutFull,
        CutMode.PartialCut => CutPartial,
        _ => Array.Empty<byte>()
    };

    /// <summary>문자열을 CutMode로 파싱</summary>
    public static CutMode ParseCutMode(string mode) => mode?.ToLower() switch
    {
        "fullcut" => CutMode.FullCut,
        "partialcut" => CutMode.PartialCut,
        "nocut" => CutMode.NoCut,
        _ => CutMode.FullCut
    };

    // ==================== 래스터 이미지 ====================

    /// <summary>
    /// 래스터 이미지 헤더 생성 (GS v 0 m xL xH yL yH)
    /// </summary>
    /// <param name="mode">0=일반, 1=2배폭, 2=2배높이, 3=4배</param>
    /// <param name="widthBytes">가로 바이트 수 (72 for 576 dots)</param>
    /// <param name="heightDots">세로 도트 수</param>
    public static byte[] RasterImageHeader(int mode, int widthBytes, int heightDots)
    {
        byte xL = (byte)(widthBytes & 0xFF);
        byte xH = (byte)((widthBytes >> 8) & 0xFF);
        byte yL = (byte)(heightDots & 0xFF);
        byte yH = (byte)((heightDots >> 8) & 0xFF);
        return new byte[] { 0x1D, 0x76, 0x30, (byte)mode, xL, xH, yL, yH };
    }

    // ==================== 상태 조회 ====================

    /// <summary>프린터 상태 조회 (DLE EOT 1)</summary>
    public static readonly byte[] StatusPrinter = { 0x10, 0x04, 0x01 };

    /// <summary>용지 상태 조회 (DLE EOT 4)</summary>
    public static readonly byte[] StatusPaper = { 0x10, 0x04, 0x04 };
}
