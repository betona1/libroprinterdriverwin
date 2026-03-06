# Libro 프린터 드라이버 설치 가이드

80mm 감열지 프린터를 Windows에서 사용하기 위한 설치 가이드입니다.
설치 후 모든 Windows 앱(브라우저, 메모장, Excel 등)에서 **"인쇄"** 메뉴로 감열지 프린터에 인쇄할 수 있습니다.

---

## 1. 다운로드

### 방법 A: GitHub Releases에서 다운로드 (권장)

1. GitHub 릴리즈 페이지로 이동합니다:
   - https://github.com/betona1/libroprinterdriverwin/releases
2. 최신 릴리즈에서 **`LibroPrinterDriver.zip`** 파일을 클릭하여 다운로드합니다.
3. 다운로드한 ZIP 파일을 원하는 위치에 압축 해제합니다.
   - 예: `C:\LibroPrinterDriver\`

압축 해제하면 다음 구조가 됩니다:
```
LibroPrinterDriver/
├── Installer/                  ← GUI 인스톨러
│   └── LibroPrinterInstaller.exe
├── Service/                    ← 인쇄 변환 서비스
│   ├── LibroPrintService.exe
│   └── appsettings.json        ← 프린터 설정
├── install_printer.bat         ← 수동 프린터 설치
├── uninstall_printer.bat       ← 프린터 제거
├── start_service.bat           ← 서비스 콘솔 실행
└── install_service.bat         ← 서비스 자동 시작 등록
```

> **.NET SDK 설치 불필요** — 실행 파일에 .NET 런타임이 포함되어 있습니다.

### 방법 B: 소스에서 직접 빌드

.NET 8.0 SDK가 설치되어 있는 경우 소스에서 빌드할 수 있습니다.

```powershell
# 1. 소스 코드 다운로드
git clone https://github.com/betona1/libroprinterdriverwin.git
cd libroprinterdriverwin

# 2. 인스톨러 빌드
dotnet publish LibroPrinterInstaller/LibroPrinterInstaller.csproj -c Release -r win-x64 --self-contained -o dist/Installer

# 3. 서비스 빌드
dotnet publish LibroPrintService/LibroPrintService.csproj -c Release -r win-x64 --self-contained -o dist/Service
copy LibroPrintService\appsettings.json dist\Service\appsettings.json
```

빌드 결과는 `dist/` 폴더에 생성됩니다.

---

## 2. 프린터 설치

### 방법 A: GUI 인스톨러 사용 (권장)

1. `Installer\LibroPrinterInstaller.exe`를 **우클릭 → 관리자 권한으로 실행**합니다.

   ![관리자 권한으로 실행](https://img.shields.io/badge/우클릭-관리자_권한으로_실행-blue)

2. 인스톨러 화면에서 순서대로 진행합니다:

#### ① 용지 크기 등록
- **"① 용지 크기 등록"** 버튼 클릭
- 80mm 감열지 전용 용지 크기 4종이 Windows에 등록됩니다:
  - 80mm x 100mm (짧은 영수증)
  - 80mm x 200mm (일반 영수증)
  - 80mm x 300mm (기본, 긴 영수증)
  - 80mm x 3276mm (연속용지)
- "용지 크기 등록 완료" 메시지 확인

#### ② 프린터 설치
- **"② 프린터 설치"** 버튼 클릭
- Windows에 **"Libro 프린터 (80mm)"** 프린터가 등록됩니다
- "프린터 설치 완료" 메시지 확인

#### ③ 연결 테스트
- 프린터 IP 주소를 확인/입력합니다 (기본: `192.168.219.209`)
- **"③ 연결 테스트"** 버튼 클릭
- 결과 확인:
  - **Ping 성공**: 프린터가 네트워크에 연결됨
  - **TCP 9100 연결 성공**: 프린터 포트가 열려있음
  - TCP 연결 실패 시 자동으로 열린 포트를 스캔합니다

#### ④ 테스트 인쇄
- **"④ 테스트 인쇄"** 버튼 클릭
- 프린터에서 테스트 페이지가 출력되면 연결 정상

### 방법 B: 배치 파일로 수동 설치

GUI 인스톨러가 작동하지 않는 경우:

1. `install_printer.bat`을 **우클릭 → 관리자 권한으로 실행**
2. 프린터가 자동으로 등록됩니다

> **참고**: 수동 설치 시 용지 크기 등록은 GUI 인스톨러에서 별도로 해야 합니다.

---

## 3. 서비스 실행

프린터 설치 후, **LibroPrintService**가 실행 중이어야 인쇄가 됩니다.
이 서비스가 인쇄 작업을 감지하여 ESC/POS 래스터 이미지로 변환 후 프린터에 전송합니다.

### 방법 A: 콘솔 모드 (테스트/확인용)

```
start_service.bat
```
- 더블클릭으로 실행
- 터미널 창에 실시간 로그가 표시됩니다
- `Ctrl+C`로 종료

### 방법 B: Windows 서비스 등록 (운영용, 권장)

```
install_service.bat → 우클릭 → 관리자 권한으로 실행
```
- PC 재시작 후에도 자동으로 실행됩니다
- 서비스 이름: `LibroPrintService`

서비스 상태 확인 (PowerShell):
```powershell
Get-Service LibroPrintService
```

---

## 4. 인쇄하기

1. 아무 앱에서 **`Ctrl+P`** (인쇄)
2. 프린터 목록에서 **"Libro 프린터 (80mm)"** 선택
3. **인쇄** 클릭

### 지원 앱 예시
| 앱 | 인쇄 방법 |
|---|---|
| Chrome / Edge | `Ctrl+P` → 프린터 선택 → 인쇄 |
| 메모장 | 파일 → 인쇄 → 프린터 선택 |
| Excel | 파일 → 인쇄 → 프린터 선택 |
| Word | 파일 → 인쇄 → 프린터 선택 |

> **팁**: 브라우저에서 인쇄 시 용지 크기를 **80mm** 계열로 설정하면 최적의 결과를 얻을 수 있습니다.

---

## 5. 프린터 설정 변경

프린터 IP 주소나 기타 설정을 변경하려면 `Service\appsettings.json` 파일을 수정합니다.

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
| `CutMode` | 커팅 모드 | `FullCut` |
| `FeedLinesBeforeCut` | 커팅 전 여백 줄 수 | `3` |
| `DitherMethod` | 흑백 변환 방식 (`Threshold` 또는 `FloydSteinberg`) | `Threshold` |
| `Threshold` | 흑백 임계값 (0~255, 낮을수록 진함) | `128` |

> 설정 변경 후 서비스를 재시작해야 적용됩니다.

---

## 6. 제거

### 프린터 + 서비스 모두 제거

```
uninstall_printer.bat → 우클릭 → 관리자 권한으로 실행
```

### 수동 제거 (PowerShell, 관리자)

```powershell
# 프린터 제거
Remove-Printer -Name "Libro 프린터 (80mm)"

# 서비스 중지 및 제거
sc stop LibroPrintService
sc delete LibroPrintService
```

---

## 문제 해결

### 인쇄가 안 됨
1. **서비스 실행 확인**: `start_service.bat`으로 서비스가 실행 중인지 확인
2. **연결 테스트**: 인스톨러의 "③ 연결 테스트"로 프린터 연결 확인
3. **프린터 포트 확인**:
   ```powershell
   Get-Printer -Name "Libro 프린터 (80mm)" | Select PortName
   ```
   - PortName이 **"NUL:"** 이어야 합니다
   - IP 주소로 되어 있으면 프린터를 재설치하세요

### 테스트 인쇄 실패
- **연결 거부**: 프린터 전원이 켜져 있는지, 같은 네트워크에 있는지 확인
- **타임아웃**: WiFi 연결 상태 확인, 유선 LAN 연결 권장
- 인스톨러의 "③ 연결 테스트"로 자동 포트 스캔 가능

### 빈 종이가 추가로 나옴
- 프린터 포트가 `NUL:`이 아닌 TCP 포트로 설정된 경우 발생
- `install_printer.bat`으로 재설치하면 해결

### 서비스가 작업을 감지 못 함
- 서비스를 **관리자 권한**으로 실행해야 스풀 디렉토리 접근 가능
- 프린터 이름이 `appsettings.json`의 `Name`과 정확히 일치해야 함

---

## 시스템 요구사항

| 항목 | 요구사항 |
|---|---|
| OS | Windows 10 / Windows 11 |
| 권한 | 관리자 권한 (설치 시) |
| 네트워크 | 프린터와 동일 네트워크 (TCP/IP) |
| 프린터 | ESC/POS 호환 80mm 감열지 프린터 |
| .NET | 불필요 (실행 파일에 포함) |

---

## 동작 원리

```
[앱] → Ctrl+P → [Windows Print Spooler] → NUL: 포트 (드라이버 출력 버림)
                        │
                        ▼ EMF 스풀 파일 보관
               [LibroPrintService]
                        │
                        ├── EMF → Bitmap (576px 폭)
                        ├── Bitmap → 흑백 변환
                        ├── ESC/POS 래스터 명령 생성
                        │
                        ▼
               [프린터] TCP 전송 (기본 9100 포트)
```

- **Generic / Text Only** 드라이버 + **NUL:** 포트로 프린터 등록
- 드라이버 출력은 버려지고, **LibroPrintService**가 EMF 스풀 파일을 가로채서 ESC/POS 래스터로 변환
- 커널 모드 드라이버 없이 C#으로 구현 → 드라이버 서명/인증서 불필요
