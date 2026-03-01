@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo  Libro 프린터 제거
echo ============================================
echo.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [오류] 관리자 권한으로 실행하세요!
    pause
    exit /b 1
)

set PRINTER_NAME=Libro 프린터 (80mm)

echo 프린터 제거 중...
powershell -NoProfile -Command "Remove-Printer -Name '%PRINTER_NAME%' -ErrorAction SilentlyContinue"
echo 완료.

echo.
echo 서비스 중지 중...
sc stop LibroPrintService >nul 2>&1
sc delete LibroPrintService >nul 2>&1
echo 완료.

echo.
echo ============================================
echo  제거 완료!
echo ============================================
pause
