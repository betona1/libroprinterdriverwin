using System.Text;

namespace LibroPrinterInstaller;

static class Program
{
    [STAThread]
    static void Main()
    {
        // EUC-KR 등 코드 페이지 인코딩 지원 (.NET 8 필수)
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
