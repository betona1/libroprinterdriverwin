@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo  LibroPrintService Windows 서비스 등록
echo  (PC 시작 시 자동 실행)
echo ============================================
echo.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [오류] 관리자 권한으로 실행하세요!
    pause
    exit /b 1
)

set SERVICE_PATH=%~dp0Service\LibroPrintService.exe

echo [1/2] 서비스 등록 중...
sc create LibroPrintService binPath="%SERVICE_PATH%" start=auto displayname="Libro Print Service"
sc description LibroPrintService "80mm 감열지 프린터 ESC/POS 변환 서비스 (192.168.219.209:9100)"

echo [2/2] 서비스 시작 중...
sc start LibroPrintService

echo.
sc query LibroPrintService | findstr STATE

echo.
echo ============================================
echo  서비스 등록 완료!
echo  PC 재시작 후에도 자동으로 실행됩니다.
echo ============================================
pause
