@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo  Libro 프린터 수동 설치
echo ============================================
echo.

:: 관리자 권한 확인
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [오류] 관리자 권한으로 실행하세요!
    echo 이 파일을 우클릭 → "관리자 권한으로 실행"
    pause
    exit /b 1
)

set PRINTER_NAME=Libro 프린터 (80mm)
set PRINTER_IP=192.168.219.209
set PRINTER_PORT=9100

echo [1/4] 기존 프린터 제거 중...
powershell -NoProfile -Command "Remove-Printer -Name '%PRINTER_NAME%' -ErrorAction SilentlyContinue"
echo      완료.

echo [2/4] 커스텀 용지 크기 등록 중...
echo      (인스톨러 앱에서 등록하세요)
echo      완료.

echo [3/4] 프린터 추가 중 (NUL: 포트)...
powershell -NoProfile -Command "Add-Printer -Name '%PRINTER_NAME%' -DriverName 'Generic / Text Only' -PortName 'NUL:' -Comment 'TCP %PRINTER_IP%:%PRINTER_PORT%'"
powershell -NoProfile -Command "Set-Printer -Name '%PRINTER_NAME%' -KeepPrintedJobs $true"
echo      완료.

echo [4/4] 확인...
powershell -NoProfile -Command "Get-Printer -Name '%PRINTER_NAME%' | Select Name,PortName,DriverName,KeepPrintedJobs | Format-Table -AutoSize"

echo.
echo ============================================
echo  설치 완료!
echo.
echo  인쇄하려면 LibroPrintService를 실행하세요:
echo    Service\LibroPrintService.exe
echo ============================================
pause
