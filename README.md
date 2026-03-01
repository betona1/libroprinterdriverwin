# Libro Printer Driver

Windows용 80mm 감열지 프린터 드라이버 시스템.
모든 Windows 앱(브라우저, 메모장, Excel 등)에서 **"인쇄"** 메뉴를 통해 80mm 감열지 프린터로 인쇄할 수 있습니다.

## 동작 원리

```
[앱] → "인쇄" → [Windows Print Spooler] → NUL: 포트 (드라이버 출력 버림)
                        │
                        ▼ EMF 스풀 파일 보관
               [LibroPrintService]
                        │
                        ├── EMF → Bitmap (576px 폭)
                        ├── Bitmap → 흑백 디더링
                        ├── ESC/POS 래스터 명령 생성
                        │
                        ▼
               [프린터] TCP 192.168.x.x:9100
```

- **Generic / Text Only** 드라이버 + **NUL:** 포트로 프린터 등록
- 드라이버 출력은 버려지고, **LibroPrintService**가 스풀 파일(EMF)을 가로채서 ESC/POS 래스터로 변환
- 커널 모드 드라이버 없이 C#으로 구현 → 드라이버 서명/인증서 불필요

## 타겟 프린터

| 항목 | 스펙 |
|---|---|
| 모델 | JY-P1000 (80mm 감열지) |
| 용지 폭 | 80mm (인쇄 72mm) |
| 해상도 | 203 DPI (576 dots/line) |
| 커팅 | Full Cut / Partial Cut |
| 통신 | TCP/IP (9100), Serial, USB |

## 빠른 시작 (배포 패키지)

`dist/` 폴더에 빌드된 실행 파일이 포함되어 있습니다. **.NET SDK 불필요**.

### 1단계: 프린터 설치

**방법 A: GUI 인스톨러**
```
dist\Installer\LibroPrinterInstaller.exe
```
- 우클릭 → **관리자 권한으로 실행**
- ① 용지 크기 등록 → ② 프린터 설치
- ③ 연결 테스트로 프린터 연결 확인
- ④ 테스트 인쇄

**방법 B: 배치 파일**
```
dist\install_printer.bat
```
- 우클릭 → **관리자 권한으로 실행**

### 2단계: 서비스 실행

**방법 A: 콘솔 모드 (테스트용)**
```
dist\start_service.bat
```
- 터미널에서 실행, 로그를 실시간 확인 가능
- `Ctrl+C`로 종료

**방법 B: Windows 서비스 등록 (운영용)**
```
dist\install_service.bat
```
- 우클릭 → **관리자 권한으로 실행**
- PC 재시작 후에도 자동 실행됨

### 3단계: 인쇄

1. 아무 앱에서 `Ctrl+P`
2. 프린터 **"Libro 프린터 (80mm)"** 선택
3. 인쇄

## 설정 변경

`dist/Service/appsettings.json` 또는 `LibroPrintService/appsettings.json`:

```json
{
  "Printer": {
    "Name": "Libro 프린터 (80mm)",
    "ConnectionType": "Network",
    "Network": {
      "Host": "192.168.219.209",
      "Port": 9100
    },
    "CutMode": "FullCut",
    "FeedLinesBeforeCut": 3,
    "DitherMethod": "Threshold",
    "Threshold": 128
  }
}
```

| 설정 | 설명 | 기본값 |
|---|---|---|
| `Network.Host` | 프린터 IP 주소 | `192.168.219.209` |
| `Network.Port` | TCP 포트 | `9100` |
| `CutMode` | 커팅 모드 (`FullCut`, `PartialCut`, `NoCut`) | `FullCut` |
| `FeedLinesBeforeCut` | 커팅 전 여백 줄 수 | `3` |
| `DitherMethod` | 흑백 변환 (`Threshold`, `FloydSteinberg`) | `Threshold` |
| `Threshold` | 흑백 임계값 (0~255, 낮을수록 진함) | `128` |

## 소스에서 빌드

### 요구사항
- .NET 8.0 SDK 이상
- Windows 10/11

### 빌드
```powershell
dotnet build LibroPrinterService.sln
```

### 배포 패키지 빌드
```powershell
dotnet publish LibroPrinterInstaller/LibroPrinterInstaller.csproj -c Release -r win-x64 --self-contained -o dist/Installer
dotnet publish LibroPrintService/LibroPrintService.csproj -c Release -r win-x64 --self-contained -o dist/Service
copy LibroPrintService\appsettings.json dist\Service\appsettings.json
```

### 개발 모드 실행
```powershell
# 인스톨러 (관리자 권한 필요)
dotnet run --project LibroPrinterInstaller

# 서비스 (콘솔 모드)
dotnet run --project LibroPrintService
```

## 프로젝트 구조

```
LibroPrinterDriver/
├── README.md                          ← 이 문서
├── CLAUDE.md                          ← 기술 상세 문서
├── LibroPrinterService.sln            ← Visual Studio 솔루션
│
├── LibroPrintService/                 ← 인쇄 변환 서비스 (핵심)
│   ├── Program.cs                     ← 서비스 진입점 + BackgroundWorker
│   ├── PrintJobWatcher.cs             ← WMI 인쇄 작업 감시
│   ├── SpoolFileReader.cs             ← SPL → EMF 추출
│   ├── BitmapToEscPos.cs              ← Bitmap → ESC/POS 래스터 변환
│   ├── EscPosCommands.cs              ← ESC/POS 명령어 상수
│   ├── PrinterConnection.cs           ← Serial/TCP 통신
│   ├── PrinterConfig.cs               ← 설정 모델
│   ├── RawPrinterHelper.cs            ← winspool.drv P/Invoke
│   └── appsettings.json               ← 프린터 설정
│
├── LibroPrinterInstaller/             ← GUI 설치 도구 (WinForms)
│   ├── Program.cs                     ← 진입점
│   ├── MainForm.cs                    ← 설치 마법사 UI
│   ├── PrinterInstaller.cs            ← 프린터/용지 등록 (Win32 API)
│   └── app.manifest                   ← UAC 관리자 권한 요청
│
├── DriverPackage/                     ← INF + GPD 드라이버 (선택사항)
│   ├── LibroPrinter.inf
│   ├── LibroPrinter.gpd
│   └── README.md
│
└── dist/                              ← 배포 패키지
    ├── install_printer.bat
    ├── uninstall_printer.bat
    ├── start_service.bat
    ├── install_service.bat
    ├── Installer/                     ← 인스톨러 EXE
    └── Service/                       ← 서비스 EXE + 설정
```

## 문제 해결

### 인쇄가 안 됨
1. **서비스 실행 확인**: `start_service.bat`으로 서비스가 실행 중인지 확인
2. **연결 테스트**: 인스톨러의 "③ 연결 테스트" 버튼으로 프린터 TCP 연결 확인
3. **프린터 포트 확인**: PowerShell에서 확인
   ```powershell
   Get-Printer -Name "Libro 프린터 (80mm)" | Select PortName
   # PortName이 "NUL:" 이어야 함. IP_xxx이면 재설치 필요.
   ```

### 테스트 인쇄 실패
- **연결 거부**: 프린터 TCP 포트(기본 9100)가 열려있는지 확인
- **타임아웃**: WiFi 연결 상태 확인, 프린터 전원 확인
- 인스톨러의 "③ 연결 테스트"로 자동 포트 스캔 가능

### 빈 종이가 추가로 나옴
- 프린터 포트가 `NUL:`이 아닌 TCP 포트로 설정된 경우 발생
- `install_printer.bat`으로 재설치하면 해결

### 서비스가 작업을 감지 못 함
- 서비스를 **관리자 권한**으로 실행해야 스풀 디렉토리 접근 가능
- 프린터 이름이 `appsettings.json`의 `Name`과 정확히 일치해야 함

## 라이선스

MIT License
