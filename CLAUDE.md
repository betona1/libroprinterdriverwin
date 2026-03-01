# Libro Printer Driver — Windows 80mm 감열지 프린터 드라이버

## 프로젝트 개요

Windows 환경에서 80mm 감열지 프린터(JY-P1000 등)를 시스템 프린터로 등록하여,
모든 Windows 앱의 "인쇄" 메뉴에서 감열지 프린터를 선택하고 인쇄할 수 있게 한다.

핵심 목표:
- 80mm (인쇄 72mm) 감열지 용지 크기 자동 등록
- A4가 아닌 감열지 크기로 정확히 인쇄
- Full Cut / Partial Cut 지원
- ESC/POS 래스터 이미지 변환
- TCP/IP 네트워크 프린터 통신

## 동작 원리 (NUL: 포트 + EMF 스풀 파일 가로채기)

### 채택 방식: Generic Driver + NUL: 포트 + C# 변환 서비스

```
[앱] → "인쇄" → [Windows Print Spooler] → NUL: 포트 (드라이버 출력 버림)
                        │
                        ▼ EMF 스풀 파일 보관 (KeepPrintedJobs)
               [LibroPrintService]
                        │
                        ├── SPL 파일에서 EMF 추출 (SpoolFileReader)
                        ├── EMF → Bitmap (576px 폭)
                        ├── Bitmap → 흑백 디더링 (BitmapToEscPos)
                        ├── ESC/POS 래스터 명령 생성
                        │
                        ▼
               [프린터] TCP 192.168.219.209:9100
```

**핵심 트릭:**
- **NUL: 포트**: Generic / Text Only 드라이버의 출력을 NUL:로 버림 (빈 용지 추가 출력 방지)
- **KeepPrintedJobs**: 스풀 파일(SPL/EMF)을 삭제하지 않고 보관
- **LibroPrintService**: 보관된 EMF 스풀 파일을 가로채서 ESC/POS 래스터로 변환 후 TCP 전송

**왜 이 방식인가?**
- 커널 모드 드라이버 없이 C#으로 전체 구현
- Port Monitor DLL 불필요 (기존 NUL: 포트 활용)
- Windows의 표준 인쇄 대화상자에서 프린터 선택 가능
- 디지털 서명/인증서 완전 불필요
- 모든 Windows 앱(브라우저, 메모장, Excel 등)에서 인쇄 가능

### Windows 인쇄 흐름

```
[앱] → GDI → [Print Spooler] → EMF 스풀 파일 → [NUL: 포트] (버림)
                  │
                  ▼ KeepPrintedJobs=true
         C:\Windows\System32\spool\PRINTERS\*.SPL
                  │
                  ▼ WMI 이벤트 감지 (Win32_PrintJob)
         [LibroPrintService]
                  │
                  ├── SPL → EMF 추출 (EMRI 레코드 파싱)
                  ├── EMF → Bitmap (Metafile → Graphics.DrawImage)
                  ├── Bitmap → 576px 리사이즈 + 흑백 변환
                  ├── ESC/POS GS v 0 래스터 명령 생성
                  ├── TCP 192.168.219.209:9100 전송
                  └── 인쇄 작업 삭제 (SetJob JOB_CONTROL_DELETE)
```

## 프로젝트 구조

```
LibroPrinterDriver/
├── README.md                              ← 사용 설명서
├── CLAUDE.md                              ← 이 문서 (기술 상세)
├── LibroPrinterService.sln               ← Visual Studio 솔루션
├── app.ico                                ← 공용 앱 아이콘
│
├── LibroPrintService/                     ← 인쇄 변환 서비스 (핵심)
│   ├── LibroPrintService.csproj
│   ├── Program.cs                         ← 서비스 진입점 + BackgroundWorker
│   ├── PrintJobWatcher.cs                 ← WMI 인쇄 작업 감시 + EMF→ESC/POS 파이프라인
│   ├── SpoolFileReader.cs                 ← SPL → EMF 추출 (EMRI 레코드 파싱)
│   ├── BitmapToEscPos.cs                  ← Bitmap → ESC/POS 래스터 변환
│   ├── EscPosCommands.cs                  ← ESC/POS 명령어 상수
│   ├── PrinterConnection.cs               ← TCP 네트워크 통신
│   ├── PrinterConfig.cs                   ← 설정 모델
│   ├── RawPrinterHelper.cs               ← winspool.drv P/Invoke
│   ├── appsettings.json                   ← 프린터 설정
│   └── app.ico                            ← 앱 아이콘
│
├── LibroPrinterInstaller/                 ← GUI 설치 도구 (WinForms)
│   ├── LibroPrinterInstaller.csproj
│   ├── Program.cs                         ← 진입점 (EUC-KR 인코딩 등록)
│   ├── MainForm.cs                        ← 설치 마법사 UI + 연결 테스트 + 테스트 인쇄
│   ├── PrinterInstaller.cs                ← 프린터/용지 등록 (Win32 API + NUL: 포트)
│   ├── app.manifest                       ← UAC 관리자 권한 요청
│   └── app.ico                            ← 앱 아이콘
│
├── DriverPackage/                         ← INF + GPD 드라이버 (선택사항)
│   ├── LibroPrinter.inf
│   ├── LibroPrinter.gpd
│   └── README.md
│
└── dist/                                  ← 배포 패키지 (.NET SDK 불필요)
    ├── install_printer.bat                ← 프린터 수동 설치 (관리자)
    ├── uninstall_printer.bat              ← 프린터/서비스 제거
    ├── start_service.bat                  ← 콘솔 모드 서비스 실행
    ├── install_service.bat                ← Windows 서비스 등록 (자동 시작)
    ├── Installer/                         ← GUI 인스톨러 EXE (self-contained)
    └── Service/                           ← 서비스 EXE + appsettings.json (self-contained)
```

## 네임스페이스

- `LibroPrinterService` — Windows Service 핵심 엔진
- `LibroPrinterInstaller` — 설치 도구

## 타겟 프린터 하드웨어

### 모델: JY-P1000 (JV COMPANY / (주)비트정보통신)

| 항목 | 스펙 |
|---|---|
| 프린터 | 3" (80mm) Thermal, auto cut, 150mm/sec max |
| 용지 폭 | 80mm |
| 인쇄 영역 | 72mm (576 dots @ 203 DPI) |
| 해상도 | 203 DPI (8 dots/mm) |
| 커팅 | Full Cut / Partial Cut 지원 |
| 통신 | TCP/IP (9100) — 현재 사용 |
| 전원 | DC 24V / 2.5A |

### 인쇄 영역 계산

```
용지 폭:         80mm
인쇄 가능 폭:    72mm
해상도:          203 DPI (8 dots/mm)
인쇄 도트 수:    72 x 8 = 576 dots
래스터 바이트 폭: 576 / 8 = 72 bytes per line
```

### ESC/POS 명령어 레퍼런스

```
명령어              바이트                  설명
─────────────────────────────────────────────────────
초기화              1B 40                  프린터 리셋
좌측 정렬           1B 61 00
중앙 정렬           1B 61 01
우측 정렬           1B 61 02
굵게 ON            1B 45 01
굵게 OFF           1B 45 00
폰트 1배           1D 21 00
폰트 2배           1D 21 11
n줄 피드            1B 64 n
래스터 이미지       1D 76 30 m xL xH yL yH d1..dk
                    m: 0=일반, 1=2배폭, 2=2배높이, 3=4배
                    xL xH: 가로 바이트수 (72=0x48, 0x00)
                    yL yH: 세로 도트수
전체 커팅           1D 56 00               Full Cut
부분 커팅           1D 56 01               Partial Cut
부분 커팅(피드)     1D 56 42 n             n도트 남기고 Partial Cut
프린터 상태         10 04 01
용지 상태           10 04 04
```

## 개발 환경

### 필수 도구

- **.NET 8.0 SDK** (Windows Service + WinForms)
- **Windows 10/11**
- **NuGet 패키지:**
  - `System.Drawing.Common` — 비트맵 처리
  - `System.IO.Ports` — Serial 통신
  - `System.Printing` — Print Spooler API
  - `Microsoft.Extensions.Hosting` — Windows Service 호스팅
  - `Microsoft.Extensions.Hosting.WindowsServices` — Windows Service 지원
  - `Microsoft.Extensions.Configuration.Json` — JSON 설정
  - `System.Management` — WMI 이벤트 감시

### 빌드 및 실행

```powershell
# 솔루션 빌드
dotnet build LibroPrinterService.sln

# 개발 모드 실행
dotnet run --project LibroPrinterInstaller   # 인스톨러 (관리자 권한 필요)
dotnet run --project LibroPrintService       # 서비스 (콘솔 모드)

# 배포 패키지 빌드
dotnet publish LibroPrinterInstaller/LibroPrinterInstaller.csproj -c Release -r win-x64 --self-contained -o dist/Installer
dotnet publish LibroPrintService/LibroPrintService.csproj -c Release -r win-x64 --self-contained -o dist/Service
copy LibroPrintService\appsettings.json dist\Service\appsettings.json
```

## 핵심 구현 상세

### 1. PrintJobWatcher — 인쇄 작업 감시 + 처리 파이프라인

WMI 이벤트로 Print Spooler의 인쇄 작업을 감지하고, EMF→ESC/POS 변환 파이프라인을 실행한다.

```csharp
// 핵심 흐름
1. WMI Win32_PrintJob __InstanceCreationEvent 구독 (1초 폴링)
2. "Libro 프린터 (80mm)" 이름의 인쇄 작업 필터링
3. 2초 대기 (스풀 파일 쓰기 완료 대기)
4. 스풀 디렉토리에서 SPL 파일 검색
5. SpoolFileReader로 EMF 데이터 추출
6. EMF → Bitmap → 576px 리사이즈
7. BitmapToEscPos로 ESC/POS 래스터 변환
8. TCP 192.168.219.209:9100으로 전송 (Init + Raster + Feed + Cut)
9. SetJob(JOB_CONTROL_DELETE)로 인쇄 작업 삭제
```

**WMI 이벤트 감시:**
```csharp
ManagementEventWatcher watcher = new ManagementEventWatcher(
    new WqlEventQuery("SELECT * FROM __InstanceCreationEvent WITHIN 1 " +
                       "WHERE TargetInstance ISA 'Win32_PrintJob'"));
```

**인쇄 작업 삭제 (P/Invoke):**
```csharp
[DllImport("winspool.drv", SetLastError = true)]
static extern bool SetJob(IntPtr hPrinter, int JobId, int Level, IntPtr pJob, int Command);
// Command = JOB_CONTROL_DELETE (5)
```

### 2. SpoolFileReader — SPL → EMF 추출

Windows Print Spooler가 생성하는 SPL 파일에서 EMF 메타파일 데이터를 추출한다.

```csharp
// 3단계 추출 전략
1. 직접 EMF 로드 시도 (파일이 순수 EMF인 경우)
2. EMRI 레코드 파싱 (SPL 파일 내부 구조)
   - EMRI 레코드: [RecordType(4B)] [DataSize(4B)] [Data...]
   - RecordType 0x01 = EMRI_METAFILE_DATA (EMF 데이터)
3. EMF 시그니처 스캔 (오프셋 40에서 " EMF" 문자열 검색)
```

**SPL 파일 접근:**
- 스풀러가 파일을 잠그므로 임시 파일로 복사 후 읽기
- 스풀 디렉토리: `C:\Windows\System32\spool\PRINTERS\`

### 3. BitmapToEscPos — Bitmap → ESC/POS 래스터

```csharp
// 변환 흐름
1. EMF → Bitmap (Metafile + Graphics.DrawImage)
2. Bitmap을 576px 폭으로 리사이즈 (비율 유지)
3. 그레이스케일 변환
4. Threshold 이진화 또는 Floyd-Steinberg 디더링
5. 하단 빈 영역 제거 (연속용지 최적화)
6. GS v 0 래스터 이미지 헤더 + 비트맵 데이터 생성
```

### 4. PrinterInstaller — 프린터 등록

NUL: 포트 + KeepPrintedJobs로 프린터를 등록한다.

```csharp
// 설치 과정
1. 커스텀 용지 크기 등록 (AddForm Win32 API)
   - "80mm x 100mm", "80mm x 200mm", "80mm x 300mm", "80mm x 3276mm"
2. "Generic / Text Only" 드라이버로 프린터 추가 (AddPrinter API)
   - PortName: "NUL:" (드라이버 출력 버림)
   - pDatatype: "NT EMF 1.008" (EMF 스풀 파일 생성 보장)
   - Attributes: PRINTER_ATTRIBUTE_LOCAL | PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS
3. 기본 용지 크기를 "80mm x 300mm"으로 설정
```

**중요 속성:**
- `PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS (0x100)`: 인쇄 후 SPL 파일 보관 → 서비스가 가로채기 가능
- `pDatatype = "NT EMF 1.008"`: GDI 렌더링을 EMF로 스풀링 보장

### 5. 인스톨러 UI (MainForm)

WinForms 기반 설치 마법사:
- ① 용지 크기 등록 (커스텀 Form 4개)
- ② 프린터 설치 (NUL: 포트 + KeepPrintedJobs)
- ③ 연결 테스트 (Ping + TCP + 자동 포트 스캔)
- ④ 테스트 인쇄 (TCP 직접 ESC/POS 전송)

## 설정 파일 (appsettings.json)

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
| `Name` | Windows 프린터 이름 | `Libro 프린터 (80mm)` |
| `ConnectionType` | 연결 방식 (`Network`) | `Network` |
| `Network.Host` | 프린터 IP 주소 | `192.168.219.209` |
| `Network.Port` | TCP 포트 | `9100` |
| `CutMode` | 커팅 모드 (`FullCut`, `PartialCut`, `NoCut`) | `FullCut` |
| `FeedLinesBeforeCut` | 커팅 전 여백 줄 수 | `3` |
| `DitherMethod` | 흑백 변환 (`Threshold`, `FloydSteinberg`) | `Threshold` |
| `Threshold` | 흑백 임계값 (0~255, 낮을수록 진함) | `128` |

## 커스텀 용지 크기 등록

Windows Print Server에 커스텀 Form을 등록하면 모든 프린터에서 사용 가능하다.

```csharp
// P/Invoke: AddForm
[StructLayout(LayoutKind.Sequential)]
struct FORM_INFO_1 {
    public int Flags;        // FORM_USER = 0
    [MarshalAs(UnmanagedType.LPTStr)]
    public string pName;     // "80mm x 300mm"
    public SIZEL Size;       // cx=80000, cy=300000 (1/1000 mm)
    public RECTL ImageableArea; // left=0, top=0, right=80000, bottom=300000
}
```

등록되는 용지 크기:
```
이름                    폭(mm)    높이(mm)    용도
80mm x 100mm           80        100         짧은 영수증
80mm x 200mm           80        200         일반 영수증
80mm x 300mm (기본)    80        300         긴 영수증 / 도서 청구기호
80mm x 3276mm          80        3276        연속용지 (최대)
```

## Win32 API 레퍼런스 (P/Invoke)

프린터 등록/관리에 필요한 Win32 API:

```csharp
// winspool.drv — 프린터 등록
[DllImport("winspool.drv")] static extern bool AddPrinter(...);
[DllImport("winspool.drv")] static extern bool AddForm(...);
[DllImport("winspool.drv")] static extern bool OpenPrinter(...);
[DllImport("winspool.drv")] static extern bool ClosePrinter(...);
[DllImport("winspool.drv")] static extern bool SetPrinter(...);

// winspool.drv — 인쇄 작업 관리
[DllImport("winspool.drv")] static extern bool SetJob(...);  // JOB_CONTROL_DELETE
[DllImport("winspool.drv")] static extern bool WritePrinter(...);

// winspool.drv — 인쇄 작업 감시 (대체 방식)
[DllImport("winspool.drv")] static extern IntPtr FindFirstPrinterChangeNotification(...);
[DllImport("winspool.drv")] static extern bool FindNextPrinterChangeNotification(...);
```

## 개발 완료 현황

- [x] **Phase 1**: ESC/POS 직접 통신 — TCP 프린터 통신, 테스트 인쇄
- [x] **Phase 2**: Bitmap → ESC/POS 변환 엔진 — 576 dots 리사이즈, Threshold/Floyd-Steinberg 디더링
- [x] **Phase 3**: 프린터 설치 도구 (WinForms) — 용지 등록, NUL: 포트 프린터 설치
- [x] **Phase 4**: Windows Service — WMI 감시, SPL→EMF→Bitmap→ESC/POS 파이프라인
- [x] **Phase 5**: 설정 UI — 연결 테스트, 자동 포트 스캔, 테스트 인쇄
- [x] **Phase 7**: 배포 패키지 — self-contained EXE, BAT 스크립트
- [ ] **Phase 6**: INF + GPD 드라이버 패키지 (선택사항)

## 기술 제약 사항

1. **드라이버 서명**: 커널 모드 드라이버 미사용 → 서명 불필요
2. **UAC 권한**: 프린터 등록/용지 추가에 관리자 권한 필요
   → 인스톨러가 app.manifest로 관리자 권한 요청
3. **Spooler 접근**: EMF 스풀 파일 접근 시 관리자 권한 필요
   → 서비스를 관리자 권한으로 실행하거나 Windows 서비스로 등록
4. **WiFi 안정성**: TCP 연결이 무선 네트워크 상태에 의존
   → 연결 실패 시 재시도 로직 + 타임아웃 처리
5. **EUC-KR 인코딩**: .NET 8에서 기본 미지원
   → `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` 필수
6. **연속용지**: Windows DEVMODE는 고정 용지 크기 전제
   → 넉넉한 높이(300mm)로 등록 후 하단 빈 영역 제거로 대응
