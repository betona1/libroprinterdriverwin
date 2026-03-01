using System.Runtime.InteropServices;

namespace LibroPrinterService;

/// <summary>
/// Windows Spooler API(winspool.drv)를 사용하여
/// 프린터에 RAW 바이트 데이터를 직접 전송한다.
///
/// 이 방식은 Serial/TCP 연결 없이 Windows에 등록된 프린터 이름만으로
/// ESC/POS 데이터를 전송할 수 있다.
/// </summary>
public static class RawPrinterHelper
{
    // ==================== P/Invoke 선언 ====================

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DOCINFOW
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string pDocName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string pDatatype;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, ref DOCINFOW pDocInfo);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBuf, int cbBuf, out int pcWritten);

    // ==================== 공개 API ====================

    /// <summary>
    /// 프린터에 RAW 바이트 데이터를 전송한다.
    /// </summary>
    /// <param name="printerName">Windows에 등록된 프린터 이름</param>
    /// <param name="data">전송할 바이트 배열 (ESC/POS 명령 포함)</param>
    /// <returns>성공 여부</returns>
    public static bool SendBytesToPrinter(string printerName, byte[] data)
    {
        IntPtr hPrinter = IntPtr.Zero;
        bool success = false;

        try
        {
            // 1. 프린터 열기
            if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero))
            {
                throw new InvalidOperationException(
                    $"OpenPrinter failed for '{printerName}'. Error: {Marshal.GetLastWin32Error()}");
            }

            // 2. 문서 시작 (RAW 데이터 타입)
            var docInfo = new DOCINFOW
            {
                pDocName = "Libro Print Job",
                pOutputFile = null,
                pDatatype = "RAW"
            };

            if (!StartDocPrinter(hPrinter, 1, ref docInfo))
            {
                throw new InvalidOperationException(
                    $"StartDocPrinter failed. Error: {Marshal.GetLastWin32Error()}");
            }

            try
            {
                // 3. 페이지 시작
                if (!StartPagePrinter(hPrinter))
                {
                    throw new InvalidOperationException(
                        $"StartPagePrinter failed. Error: {Marshal.GetLastWin32Error()}");
                }

                try
                {
                    // 4. 데이터 쓰기
                    IntPtr pData = Marshal.AllocHGlobal(data.Length);
                    try
                    {
                        Marshal.Copy(data, 0, pData, data.Length);
                        if (!WritePrinter(hPrinter, pData, data.Length, out int written))
                        {
                            throw new InvalidOperationException(
                                $"WritePrinter failed. Error: {Marshal.GetLastWin32Error()}");
                        }
                        success = (written == data.Length);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(pData);
                    }
                }
                finally
                {
                    EndPagePrinter(hPrinter);
                }
            }
            finally
            {
                EndDocPrinter(hPrinter);
            }
        }
        finally
        {
            if (hPrinter != IntPtr.Zero)
                ClosePrinter(hPrinter);
        }

        return success;
    }

    /// <summary>
    /// 이미지를 ESC/POS 래스터로 변환하여 프린터에 전송한다.
    /// 단일 호출로 변환 + 전송을 완료하는 편의 메서드.
    /// </summary>
    public static bool PrintImage(string printerName, System.Drawing.Bitmap bitmap, PrinterConfig config)
    {
        var converter = new BitmapToEscPos(config);
        var cutMode = EscPosCommands.ParseCutMode(config.CutMode);

        using var ms = new MemoryStream();
        ms.Write(EscPosCommands.Init);
        ms.Write(converter.Convert(bitmap));
        ms.Write(EscPosCommands.FeedLines(config.FeedLinesBeforeCut));
        ms.Write(EscPosCommands.GetCutCommand(cutMode));

        return SendBytesToPrinter(printerName, ms.ToArray());
    }
}
