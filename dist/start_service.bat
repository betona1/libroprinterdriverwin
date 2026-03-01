@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo  LibroPrintService 시작
echo  (ESC/POS 변환 + TCP 전송)
echo ============================================
echo.
echo  프린터 IP: 192.168.219.209:9100
echo  Ctrl+C 로 종료
echo.
echo ============================================
echo.

cd /d "%~dp0Service"
LibroPrintService.exe
pause
