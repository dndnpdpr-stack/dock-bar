@chcp 65001 >nul
@echo off
rem ※ 위의 chcp 줄은 반드시 첫 줄이어야 한다. cmd는 배치 파일을 한 줄씩 현재 코드페이지로 읽기 때문에,
rem   UTF-8로 바꾸기 전에 한글이 나오면 줄이 깨져서 엉뚱한 명령이 실행된다.
rem
rem Dock Bar 설치: 같은 폴더의 DockBar.exe를 %LOCALAPPDATA%\DockBar 로 복사하고 실행한다.
rem 자동 시작(로그인 시 실행)은 독이 처음 실행될 때 스스로 등록한다.
setlocal
set "SRC=%~dp0DockBar.exe"
set "DEST=%LOCALAPPDATA%\DockBar"

if not exist "%SRC%" (
    echo [오류] install.cmd 옆에 DockBar.exe가 없습니다.
    echo        zip 파일의 압축을 먼저 푼 다음, 풀린 폴더에서 install.cmd를 실행하세요.
    pause
    exit /b 1
)

echo Dock Bar를 설치합니다: %DEST%

rem 이미 실행 중이면 exe가 잠겨 있어서 덮어쓸 수 없으므로 종료 (업데이트 설치)
taskkill /im DockBar.exe /f >nul 2>&1
ping -n 2 127.0.0.1 >nul

if not exist "%DEST%" mkdir "%DEST%"
copy /y "%SRC%" "%DEST%\DockBar.exe" >nul
if errorlevel 1 (
    echo [오류] 복사에 실패했습니다.
    pause
    exit /b 1
)

start "" "%DEST%\DockBar.exe"

echo.
echo 설치가 끝났습니다.
echo  - 화면 위쪽 가운데에 마우스를 잠깐 올려 두면 독이 나타납니다.
echo  - 독이나 알림 영역(트레이) 아이콘을 우클릭하면 메뉴가 나옵니다.
echo  - Windows에 로그인하면 자동으로 실행됩니다.
echo.
pause
