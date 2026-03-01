using System.Net.Sockets;

namespace LibroPrinterInstaller;

/// <summary>
/// Libro 프린터 설치 마법사 메인 폼.
/// </summary>
public class MainForm : Form
{
    // UI 컨트롤
    private GroupBox _grpConnection = null!;
    private RadioButton _rbSerial = null!;
    private RadioButton _rbNetwork = null!;
    private ComboBox _cmbComPort = null!;
    private TextBox _txtBaudRate = null!;
    private TextBox _txtHost = null!;
    private TextBox _txtPort = null!;
    private TextBox _txtPrinterName = null!;
    private ComboBox _cmbCutMode = null!;
    private Button _btnInstall = null!;
    private Button _btnUninstall = null!;
    private Button _btnTestPrint = null!;
    private Button _btnTestConnect = null!;
    private Button _btnAddPaperSizes = null!;
    private TextBox _txtLog = null!;

    public MainForm()
    {
        Text = "Libro 프린터 설치 도구";
        Size = new Size(550, 720);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        // 앱 아이콘 설정
        var iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);

        InitializeComponents();
        LoadComPorts();
        ToggleConnectionUI();
    }

    private void InitializeComponents()
    {
        int y = 15;

        // 프린터 이름
        AddLabel("프린터 이름:", 15, y);
        _txtPrinterName = AddTextBox("Libro 프린터 (80mm)", 130, y, 380);
        y += 35;

        // 연결 설정 그룹
        _grpConnection = new GroupBox { Text = "연결 설정", Location = new Point(15, y), Size = new Size(500, 160) };
        Controls.Add(_grpConnection);

        _rbSerial = new RadioButton { Text = "Serial (COM)", Location = new Point(15, 25), AutoSize = true };
        _rbNetwork = new RadioButton { Text = "Network (TCP/IP)", Location = new Point(200, 25), Checked = true, AutoSize = true };
        _rbSerial.CheckedChanged += (_, _) => ToggleConnectionUI();
        _grpConnection.Controls.AddRange(new Control[] { _rbSerial, _rbNetwork });

        // Serial 설정
        AddLabel("COM 포트:", 15, 55, _grpConnection);
        _cmbComPort = new ComboBox { Location = new Point(130, 52), Size = new Size(120, 25), DropDownStyle = ComboBoxStyle.DropDownList };
        _grpConnection.Controls.Add(_cmbComPort);

        AddLabel("Baud Rate:", 270, 55, _grpConnection);
        _txtBaudRate = AddTextBox("115200", 370, 52, 110, _grpConnection);

        // Network 설정
        AddLabel("IP 주소:", 15, 90, _grpConnection);
        _txtHost = AddTextBox("192.168.219.209", 130, 87, 200, _grpConnection);

        AddLabel("포트:", 350, 90, _grpConnection);
        _txtPort = AddTextBox("9100", 400, 87, 80, _grpConnection);

        // 커팅 모드
        AddLabel("커팅 모드:", 15, 125, _grpConnection);
        _cmbCutMode = new ComboBox
        {
            Location = new Point(130, 122),
            Size = new Size(150, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbCutMode.Items.AddRange(new object[] { "전체 커팅 (Full Cut)", "부분 커팅 (Partial Cut)", "커팅 없음" });
        _cmbCutMode.SelectedIndex = 0;
        _grpConnection.Controls.Add(_cmbCutMode);

        y += 175;

        // 버튼 Row 1
        _btnAddPaperSizes = new Button { Text = "① 용지 크기 등록", Location = new Point(15, y), Size = new Size(240, 35) };
        _btnAddPaperSizes.Click += BtnAddPaperSizes_Click;
        Controls.Add(_btnAddPaperSizes);

        _btnInstall = new Button { Text = "② 프린터 설치", Location = new Point(270, y), Size = new Size(245, 35) };
        _btnInstall.Click += BtnInstall_Click;
        Controls.Add(_btnInstall);

        y += 45;

        // 버튼 Row 2
        _btnTestConnect = new Button { Text = "③ 연결 테스트", Location = new Point(15, y), Size = new Size(160, 35) };
        _btnTestConnect.Click += BtnTestConnect_Click;
        Controls.Add(_btnTestConnect);

        _btnTestPrint = new Button { Text = "④ 테스트 인쇄", Location = new Point(185, y), Size = new Size(160, 35) };
        _btnTestPrint.Click += BtnTestPrint_Click;
        Controls.Add(_btnTestPrint);

        _btnUninstall = new Button { Text = "프린터 제거", Location = new Point(355, y), Size = new Size(160, 35), ForeColor = Color.Red };
        _btnUninstall.Click += BtnUninstall_Click;
        Controls.Add(_btnUninstall);

        y += 50;

        // 로그
        AddLabel("로그:", 15, y);
        y += 20;
        _txtLog = new TextBox
        {
            Location = new Point(15, y),
            Size = new Size(500, 200),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            ReadOnly = true,
            Font = new Font("Consolas", 9)
        };
        Controls.Add(_txtLog);
    }

    // ==================== 이벤트 핸들러 ====================

    private void BtnAddPaperSizes_Click(object? sender, EventArgs e)
    {
        try
        {
            Log("커스텀 용지 크기 등록 중...");
            bool result = PrinterInstaller.AddLibroPaperSizes();
            Log(result
                ? "V 용지 크기 등록 완료 (80mm x 100/200/300/3276mm)"
                : "! 일부 용지 등록 실패 (이미 존재할 수 있음)");
        }
        catch (Exception ex)
        {
            Log($"X 오류: {ex.Message}");
        }
    }

    private void BtnInstall_Click(object? sender, EventArgs e)
    {
        try
        {
            string printerName = _txtPrinterName.Text.Trim();
            string host = _txtHost.Text.Trim();
            int port = int.TryParse(_txtPort.Text.Trim(), out int p) ? p : 9100;

            // 1. 용지 크기 먼저 등록
            Log("커스텀 용지 크기 등록 중...");
            PrinterInstaller.AddLibroPaperSizes();
            Log("V 용지 크기 등록 완료");

            // 2. 프린터 설치 (NUL: 포트 — 실제 전송은 LibroPrintService가 담당)
            Log($"프린터 설치 중: {printerName}");
            Log($"  실제 프린터: {host}:{port}");
            PrinterInstaller.AddLibroPrinter(printerName, host, port);
            Log($"V 프린터 설치 완료: {printerName}");
            Log("  드라이버: Generic / Text Only");
            Log("  포트: NUL: (LibroPrintService가 ESC/POS 변환 후 TCP 전송)");
            Log("  기본 용지: 80mm x 300mm");
            Log("");
            Log("! LibroPrintService를 실행해야 실제 인쇄가 됩니다.");
        }
        catch (Exception ex)
        {
            Log($"X 설치 실패: {ex.Message}");
        }
    }

    private void BtnUninstall_Click(object? sender, EventArgs e)
    {
        string printerName = _txtPrinterName.Text.Trim();
        var result = MessageBox.Show(
            $"프린터 '{printerName}'을 제거하시겠습니까?",
            "확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if (result != DialogResult.Yes) return;

        try
        {
            PrinterInstaller.RemovePrinter(printerName);
            Log($"V 프린터 제거 완료: {printerName}");
        }
        catch (Exception ex)
        {
            Log($"X 제거 실패: {ex.Message}");
        }
    }

    /// <summary>연결 테스트: Ping + TCP 포트 연결 + 자동 포트 스캔</summary>
    private async void BtnTestConnect_Click(object? sender, EventArgs e)
    {
        _btnTestConnect.Enabled = false;
        string host = _txtHost.Text.Trim();
        int port = int.TryParse(_txtPort.Text.Trim(), out int p) ? p : 9100;

        Log($"=== 연결 진단: {host}:{port} ===");

        try
        {
            // 1. Ping 테스트
            Log($"[1/2] Ping {host}...");
            try
            {
                using var ping = new System.Net.NetworkInformation.Ping();
                var pingResult = await ping.SendPingAsync(host, 3000);
                if (pingResult.Status == System.Net.NetworkInformation.IPStatus.Success)
                    Log($"  V Ping 성공 ({pingResult.RoundtripTime}ms)");
                else
                    Log($"  X Ping 실패: {pingResult.Status}");
            }
            catch (Exception ex)
            {
                Log($"  X Ping 오류: {ex.Message}");
            }

            // 2. TCP 연결 테스트
            Log($"[2/2] TCP {host}:{port} 연결 시도...");
            bool connected = false;
            try
            {
                using var client = new TcpClient();
                var connectTask = client.ConnectAsync(host, port);
                if (await Task.WhenAny(connectTask, Task.Delay(5000)) == connectTask)
                {
                    await connectTask;
                    connected = true;
                    Log($"  V TCP 연결 성공!");

                    // ESC/POS 상태 조회
                    Log($"  프린터 상태 조회 (DLE EOT 1)...");
                    var stream = client.GetStream();
                    stream.ReadTimeout = 3000;
                    stream.WriteTimeout = 3000;
                    stream.Write(new byte[] { 0x10, 0x04, 0x01 });
                    stream.Flush();
                    await Task.Delay(500);
                    if (stream.DataAvailable)
                    {
                        byte[] buf = new byte[32];
                        int read = stream.Read(buf, 0, buf.Length);
                        Log($"  V 프린터 응답: [{string.Join(" ", buf.Take(read).Select(b => b.ToString("X2")))}]");
                    }
                    else
                    {
                        Log($"  ! 프린터 응답 없음 (정상일 수 있음)");
                    }
                }
                else
                {
                    Log($"  X TCP 연결 타임아웃 (5초)");
                }
            }
            catch (SocketException sex)
            {
                Log($"  X TCP 연결 실패: {sex.Message}");
                Log($"    SocketError: {sex.SocketErrorCode}");
            }
            catch (Exception ex)
            {
                Log($"  X TCP 오류: {ex.Message}");
            }

            // 3. 연결 실패 시 자동 포트 스캔
            if (!connected)
            {
                Log($"");
                Log($"  포트 {port} 연결 불가. 다른 포트 스캔 중...");
                int[] scanPorts = { 9100, 4000, 8000, 8080, 515, 631, 80, 23, 443, 1234, 2000, 3000, 5000, 6000 };
                bool foundAny = false;

                foreach (int testPort in scanPorts)
                {
                    if (testPort == port) continue;
                    try
                    {
                        using var testClient = new TcpClient();
                        var testTask = testClient.ConnectAsync(host, testPort);
                        if (await Task.WhenAny(testTask, Task.Delay(1500)) == testTask)
                        {
                            await testTask;
                            Log($"  >> 포트 {testPort} 열림!");
                            foundAny = true;
                            testClient.Close();
                        }
                    }
                    catch { }
                }

                if (!foundAny)
                    Log($"  스캔한 모든 포트가 닫혀있습니다.");
                else
                    Log($"  위 열린 포트를 '포트' 필드에 입력 후 다시 테스트하세요.");

                Log($"");
                Log($"  프린터 설정에서 TCP/RAW 포트를 확인하세요.");
            }
        }
        catch (Exception ex)
        {
            Log($"X 예상치 못한 오류: {ex.Message}");
        }
        finally
        {
            Log("=== 연결 진단 끝 ===");
            _btnTestConnect.Enabled = true;
        }
    }

    /// <summary>ESC/POS 직접 TCP 전송으로 테스트 인쇄</summary>
    private async void BtnTestPrint_Click(object? sender, EventArgs e)
    {
        _btnTestPrint.Enabled = false;

        try
        {
            string host = _txtHost.Text.Trim();
            int port = int.TryParse(_txtPort.Text.Trim(), out int p) ? p : 9100;

            Log($"테스트 인쇄 시작: {host}:{port}");

            // ESC/POS 테스트 명령 생성
            Log("  ESC/POS 명령 생성 중...");
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x1B, 0x40 });           // 초기화
            ms.Write(new byte[] { 0x1B, 0x61, 0x01 });     // 중앙 정렬
            ms.Write(new byte[] { 0x1D, 0x21, 0x11 });     // 2배 크기

            // 인코딩 (EUC-KR → ASCII 폴백)
            System.Text.Encoding enc;
            try
            {
                enc = System.Text.Encoding.GetEncoding("EUC-KR");
                Log("  인코딩: EUC-KR");
            }
            catch
            {
                enc = System.Text.Encoding.ASCII;
                Log("  인코딩: ASCII (EUC-KR 사용 불가)");
            }

            ms.Write(enc.GetBytes("Libro Printer Test\n"));

            ms.Write(new byte[] { 0x1D, 0x21, 0x00 });     // 1배 크기
            ms.Write(new byte[] { 0x1B, 0x61, 0x00 });     // 좌측 정렬

            ms.Write(enc.GetBytes("================================\n"));
            ms.Write(enc.GetBytes($"IP: {host}:{port}\n"));
            ms.Write(enc.GetBytes($"Paper: 80mm (Print 72mm)\n"));
            ms.Write(enc.GetBytes($"Resolution: 203 DPI\n"));
            ms.Write(enc.GetBytes($"Width: 576 dots\n"));
            ms.Write(enc.GetBytes($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n"));
            ms.Write(enc.GetBytes("================================\n"));

            ms.Write(new byte[] { 0x1B, 0x64, 0x03 });     // 3줄 피드
            ms.Write(new byte[] { 0x1D, 0x56, 0x00 });     // Full Cut

            var data = ms.ToArray();
            Log($"  데이터 크기: {data.Length} bytes");

            if (_rbSerial.Checked)
            {
                string portName = _cmbComPort.SelectedItem?.ToString() ?? "COM3";
                int baudRate = int.TryParse(_txtBaudRate.Text, out int br) ? br : 115200;

                Log($"  Serial 연결: {portName} @ {baudRate}");
                using var serialPort = new System.IO.Ports.SerialPort(portName, baudRate);
                serialPort.Open();
                serialPort.Write(data, 0, data.Length);
                serialPort.Close();
                Log($"V Serial 테스트 인쇄 완료 ({portName})");
            }
            else
            {
                Log($"  TCP 연결 중: {host}:{port} (5초 타임아웃)...");
                using var client = new TcpClient();
                var connectTask = client.ConnectAsync(host, port);
                if (await Task.WhenAny(connectTask, Task.Delay(5000)) != connectTask)
                {
                    Log($"X TCP 연결 타임아웃!");
                    Log($"  '③ 연결 테스트'를 먼저 실행하여 포트를 확인하세요.");
                    return;
                }
                await connectTask;
                Log($"  TCP 연결됨. 데이터 전송 중...");

                var stream = client.GetStream();
                stream.WriteTimeout = 5000;
                await stream.WriteAsync(data);
                await stream.FlushAsync();
                Log($"V TCP 테스트 인쇄 완료! ({data.Length} bytes → {host}:{port})");
            }
        }
        catch (SocketException sex)
        {
            Log($"X 네트워크 오류: {sex.Message}");
            Log($"  SocketError: {sex.SocketErrorCode}");
            Log($"  '③ 연결 테스트'로 포트를 확인하세요.");
        }
        catch (Exception ex)
        {
            Log($"X 테스트 인쇄 실패: {ex.GetType().Name}");
            Log($"  {ex.Message}");
            if (ex.InnerException != null)
                Log($"  Inner: {ex.InnerException.Message}");
        }
        finally
        {
            _btnTestPrint.Enabled = true;
        }
    }

    // ==================== UI 헬퍼 ====================

    private void ToggleConnectionUI()
    {
        bool isSerial = _rbSerial.Checked;
        _cmbComPort.Enabled = isSerial;
        _txtBaudRate.Enabled = isSerial;
        _txtHost.Enabled = !isSerial;
        _txtPort.Enabled = !isSerial;
    }

    private void LoadComPorts()
    {
        _cmbComPort.Items.Clear();
        foreach (var port in PrinterInstaller.GetAvailableComPorts())
        {
            _cmbComPort.Items.Add(port);
        }
        if (_cmbComPort.Items.Count > 0) _cmbComPort.SelectedIndex = 0;
    }

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            Invoke(() => Log(message));
            return;
        }
        _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
    }

    private Label AddLabel(string text, int x, int y, Control? parent = null)
    {
        var label = new Label { Text = text, Location = new Point(x, y + 3), AutoSize = true };
        (parent ?? this).Controls.Add(label);
        return label;
    }

    private TextBox AddTextBox(string defaultText, int x, int y, int width, Control? parent = null)
    {
        var textBox = new TextBox { Text = defaultText, Location = new Point(x, y), Size = new Size(width, 25) };
        (parent ?? this).Controls.Add(textBox);
        return textBox;
    }
}
