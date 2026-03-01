# DriverPackage — INF + GPD (선택사항, Phase 6)

이 폴더는 Windows 정식 프린터 드라이버 패키지입니다.

## 주의사항

- V3 UniDrv 기반 드라이버로, Microsoft는 V4를 권장합니다.
- **WHQL 인증** 또는 **EV 코드사인 인증서**가 없으면 Windows 10/11에서 설치 시 경고가 뜹니다.
- 현재는 GPD/INF 스켈레톤만 포함되어 있으며, 렌더링 플러그인(C++ DLL)은 미구현입니다.
- **권장**: Phase 1~5의 C# 서비스 방식을 먼저 완성한 후, 필요 시 이 드라이버 패키지를 개발하세요.

## 파일 설명

- `LibroPrinter.inf` — 드라이버 설치 정보
- `LibroPrinter.gpd` — 용지 크기, 해상도, ESC/POS 명령어 정의

## 수동 설치 (테스트용)

```powershell
# 관리자 PowerShell
pnputil /add-driver LibroPrinter.inf
# 또는
rundll32 printui.dll,PrintUIEntry /ia /m "80mm Libro Printer" /f LibroPrinter.inf
```
