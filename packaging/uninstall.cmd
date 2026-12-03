@chcp 65001 >nul
@echo off
rem ※ 위의 chcp 줄은 반드시 첫 줄이어야 한다 (install.cmd 참고).
rem
rem Dock Bar 제거: 독 종료 → 자동 시작 해제 → 프로그램 폴더 삭제.
rem 설정 파일(%APPDATA%\DockBar)은 남겨 둔다. 다시 설치하면 앱 목록이 그대로 돌아온다.
setlocal

echo Dock Bar를 제거합니다.

taskkill /im DockBar.exe /f >nul 2>&1
ping -n 2 127.0.0.1 >nul

reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v DockBar /f >nul 2>&1

if exist "%LOCALAPPDATA%\DockBar" rmdir /s /q "%LOCALAPPDATA%\DockBar"

echo.
echo 제거가 끝났습니다.
echo 설정(앱 목록)은 %APPDATA%\DockBar 에 남아 있습니다. 필요 없으면 그 폴더를 지우세요.
echo.
pause
