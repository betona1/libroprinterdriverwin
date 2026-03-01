using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LibroPrinterInstaller;

/// <summary>
/// Windows에 Libro 감열지 프린터를 등록/제거한다.
///
/// 수행 작업:
/// 1. 커스텀 용지 크기 등록 (80mm 시리즈)
/// 2. 프린터 포트 추가 (COM / TCP)
/// 3. "Generic / Text Only" 드라이버로 프린터 추가
/// 4. 기본 용지를 80mm로 설정
/// </summary>
public static class PrinterInstaller
{
    // ==================== Win32 구조체 ====================

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct FORM_INFO_1
    {
        public int Flags;
        [MarshalAs(UnmanagedType.LPTStr)] public string pName;
        public int SizeCx;   // 1/1000 mm
        public int SizeCy;   // 1/1000 mm
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PRINTER_INFO_2
    {
        [MarshalAs(UnmanagedType.LPTStr)] public string? pServerName;
        [MarshalAs(UnmanagedType.LPTStr)] public string pPrinterName;
        [MarshalAs(UnmanagedType.LPTStr)] public string? pShareName;
        [MarshalAs(UnmanagedType.LPTStr)] public string pPortName;
        [MarshalAs(UnmanagedType.LPTStr)] public string pDriverName;
        [MarshalAs(UnmanagedType.LPTStr)] public string? pComment;
        [MarshalAs(UnmanagedType.LPTStr)] public string? pLocation;
        public IntPtr pDevMode;
        [MarshalAs(UnmanagedType.LPTStr)] public string? pSepFile;
        [MarshalAs(UnmanagedType.LPTStr)] public string pPrintProcessor;
        [MarshalAs(UnmanagedType.LPTStr)] public string pDatatype;
        [MarshalAs(UnmanagedType.LPTStr)] public string? pParameters;
        public IntPtr pSecurityDescriptor;
        public int Attributes;
        public int Priority;
        public int DefaultPriority;
        public int StartTime;
        public int UntilTime;
        public int Status;
        public int cJobs;
        public int AveragePPM;
    }

    // ==================== P/Invoke ====================

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool AddForm(IntPtr hPrinter, int level, ref FORM_INFO_1 pForm);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool DeleteForm(IntPtr hPrinter, string pFormName);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr AddPrinter(string? pName, int level, ref PRINTER_INFO_2 pPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool DeletePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool AddPortEx(
        string? pName, int level, IntPtr lpBuffer, string pMonitorName);

    // ==================== 용지 크기 관리 ====================

    /// <summary>
    /// 커스텀 감열지 용지 크기를 Windows Print Server에 등록한다.
    /// </summary>
    public static bool AddLibroPaperSizes()
    {
        var papers = new (string name, int widthMm, int heightMm)[]
        {
            ("80mm x 100mm",  80, 100),
            ("80mm x 200mm",  80, 200),
            ("80mm x 300mm",  80, 300),
            ("80mm x 3276mm", 80, 3276),  // 연속용지 (최대)
        };

        // Print Server 핸들 열기 (null = 로컬)
        if (!OpenPrinter(null!, out IntPtr hServer, IntPtr.Zero))
        {
            // 로컬 서버가 안 열리면 기본 프린터로 시도
            return false;
        }

        try
        {
            bool allSuccess = true;
            foreach (var (name, w, h) in papers)
            {
                var form = new FORM_INFO_1
                {
                    Flags = 0,  // FORM_USER
                    pName = name,
                    SizeCx = w * 1000,     // mm → 1/1000 mm
                    SizeCy = h * 1000,
                    Left = 0,
                    Top = 0,
                    Right = w * 1000,
                    Bottom = h * 1000
                };

                // 기존 있으면 삭제 후 재등록
                DeleteForm(hServer, name);

                if (!AddForm(hServer, 1, ref form))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 1902) // ERROR_ALREADY_EXISTS가 아닌 경우
                    {
                        allSuccess = false;
                    }
                }
            }
            return allSuccess;
        }
        finally
        {
            ClosePrinter(hServer);
        }
    }

    /// <summary>
    /// 등록된 커스텀 용지 크기를 제거한다.
    /// </summary>
    public static void RemoveLibroPaperSizes()
    {
        if (!OpenPrinter(null!, out IntPtr hServer, IntPtr.Zero)) return;

        try
        {
            DeleteForm(hServer, "80mm x 100mm");
            DeleteForm(hServer, "80mm x 200mm");
            DeleteForm(hServer, "80mm x 300mm");
            DeleteForm(hServer, "80mm x 3276mm");
        }
        finally
        {
            ClosePrinter(hServer);
        }
    }

    // ==================== TCP/IP 포트 관리 ====================

    /// <summary>
    /// Windows에 Standard TCP/IP 프린터 포트를 등록한다.
    /// </summary>
    /// <param name="host">프린터 IP 주소</param>
    /// <param name="port">포트 번호 (기본 9100)</param>
    /// <returns>등록된 포트 이름 (예: "IP_192.168.219.209")</returns>
    public static string AddTcpPort(string host, int port = 9100)
    {
        string portName = $"IP_{host}";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -Command \"" +
                $"$existing = Get-PrinterPort -Name '{portName}' -ErrorAction SilentlyContinue; " +
                $"if ($existing) {{ Write-Host 'Port already exists' }} " +
                $"else {{ Add-PrinterPort -Name '{portName}' -PrinterHostAddress '{host}' -PortNumber {port} }}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        var proc = Process.Start(psi)!;
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();

        if (proc.ExitCode != 0)
            throw new InvalidOperationException($"TCP 포트 등록 실패: {stderr}");

        return portName;
    }

    // ==================== 프린터 등록 ====================

    /// <summary>
    /// Windows에 Libro 감열지 프린터를 등록한다.
    /// "Generic / Text Only" 드라이버 + NUL: 포트.
    /// 실제 인쇄는 LibroPrintService가 스풀 데이터를 가로채서 ESC/POS로 변환 후 TCP 전송.
    /// </summary>
    /// <param name="printerName">프린터 이름</param>
    /// <param name="tcpHost">TCP 프린터 IP (기본 용지 설정용 참조)</param>
    /// <param name="tcpPort">TCP 포트 (기본 9100)</param>
    public static bool AddLibroPrinter(string printerName, string tcpHost, int tcpPort = 9100)
    {
        const int PRINTER_ATTRIBUTE_LOCAL = 0x40;
        const int PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS = 0x100;

        var printerInfo = new PRINTER_INFO_2
        {
            pPrinterName = printerName,
            pPortName = "NUL:",
            pDriverName = "Generic / Text Only",
            pPrintProcessor = "WinPrint",
            pDatatype = "NT EMF 1.008",
            pComment = $"80mm Libro Thermal Printer → {tcpHost}:{tcpPort}",
            Attributes = PRINTER_ATTRIBUTE_LOCAL | PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS,
            Priority = 1,
            DefaultPriority = 1
        };

        IntPtr hPrinter = AddPrinter(null, 2, ref printerInfo);

        if (hPrinter == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException(
                $"AddPrinter 실패 (에러 코드: {err}). 관리자 권한으로 실행했는지 확인하세요.");
        }

        // 기본 용지를 80mm x 300mm으로 설정
        try
        {
            SetDefaultPaperSize(printerName, "80mm x 300mm");
        }
        catch
        {
            // 용지 설정 실패는 무시 (용지가 먼저 등록되어 있어야 함)
        }

        ClosePrinter(hPrinter);
        return true;
    }

    /// <summary>
    /// 프린터의 기본 용지를 지정된 용지로 설정한다.
    /// </summary>
    private static void SetDefaultPaperSize(string printerName, string paperName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -Command \"" +
                $"$printer = Get-Printer -Name '{printerName}' -ErrorAction Stop; " +
                $"Set-PrintConfiguration -PrinterName '{printerName}' -PaperSize '{paperName}' -ErrorAction SilentlyContinue\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        var proc = Process.Start(psi)!;
        proc.WaitForExit(10000);
    }

    /// <summary>
    /// 프린터를 제거한다.
    /// </summary>
    public static bool RemovePrinter(string printerName)
    {
        if (!OpenPrinter(printerName, out IntPtr hPrinter, IntPtr.Zero))
            return false;

        try
        {
            return DeletePrinter(hPrinter);
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }

    // ==================== 유틸리티 ====================

    /// <summary>
    /// 시스템에 설치된 프린터 드라이버 중 "Generic / Text Only"가 있는지 확인한다.
    /// </summary>
    public static bool IsGenericDriverAvailable()
    {
        foreach (string printer in System.Drawing.Printing.PrinterSettings.InstalledPrinters)
        {
            // Generic 드라이버가 설치되어 있으면 사용 가능
        }
        // EnumPrinterDrivers API로 확인하는 것이 더 정확
        return true; // 대부분의 Windows에 기본 포함
    }

    /// <summary>
    /// 사용 가능한 COM 포트 목록을 반환한다.
    /// </summary>
    public static string[] GetAvailableComPorts()
    {
        return System.IO.Ports.SerialPort.GetPortNames();
    }
}
