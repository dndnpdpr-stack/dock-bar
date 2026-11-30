# Dock Bar — 요구사항 명세 (SPEC)

> 새 세션에서 이 문서만 읽고 바로 구현을 시작할 수 있도록 정리한 문서입니다.
> 작성일: 2026-11-30

## 1. 배경

현재 오픈소스 독 **Prowler Dock Bar** (Microsoft Store/MSIX 앱, `16582DCO.ProwlerDockBar` v1.0.14.0)를 사용 중인데 아래 버그가 있어 직접 구현한다.

| 문제 | 원인 | 현재 상태 |
|---|---|---|
| 시작프로그램에 등록해도 Windows 시작 시 자동 실행 안 됨 | 시작프로그램 바로가기가 `C:\Program Files\WindowsApps\...\Prowler.DockBar.exe`를 직접 가리킴. MSIX 앱은 exe 직접 실행이 막혀 있을 수 있고, 경로에 버전이 포함돼 업데이트 시 깨짐. 앱에 `StartupTask`도 없음 | **임시 조치함**: 바로가기를 `explorer.exe shell:AppsFolder\16582DCO.ProwlerDockBar_b947gppv4z32y!App`으로 변경 (재부팅 검증 필요) |
| 여러 번 실행하면 독이 중복으로 뜸 | 앱에 단일 인스턴스 처리가 없음 | 외부에서 해결 불가 → **직접 구현의 주 목적** |

## 2. 기술 결정

| 항목 | 결정 | 이유 |
|---|---|---|
| 언어/프레임워크 | **C# / .NET 8 (LTS) / WPF** | Win32 API 호출(P/Invoke)이 쉽고, 투명 창·아이콘 추출·애니메이션이 편함. 문법이 Java와 비슷해 사용자가 직접 수정하기 쉬움 |
| IDE | **VS Code + `C#` 확장 (ms-dotnettools.csharp)** | 무료이고 회사에서 써도 라이선스 문제 없음. **C# Dev Kit는 설치하지 않음** (기업 사용 시 라이선스 조건 있음) |
| 빌드/실행 | `dotnet build`, `dotnet run`, `dotnet publish` | IDE 없이도 명령어로 가능 |
| 외부 라이브러리 | 최소화 (가능하면 없음) | 유지보수 단순화 |

검토했지만 선택하지 않은 것: Java(JavaFX, 무겁고 Windows 연동이 번거로움), Electron(무거움, 아이콘이 최대 32px), Tauri(Rust 필요), C++(수정이 어려움), WinUI 3(투명 창 처리가 번거로움).

## 3. 환경

- OS: Windows 11 Enterprise
- **.NET SDK 미설치** → 먼저 설치 필요: `winget install Microsoft.DotNet.SDK.8`
- 프로젝트 경로: `D:\myproject\dock-bar` (현재 git 저장소 아님 → 시작 시 `git init` 권장)

## 4. 기능 요구사항

### 1단계 — MVP (이번 목표, 세션 약 1회 분량)

1. **독 창**
   - 주 모니터 **상단 중앙**에 표시 (기존 Prowler와 같은 위치)
   - 반투명 둥근 사각형 배경, 테두리 없음
   - 항상 위(Topmost)
   - **작업 표시줄과 Alt+Tab에 표시되지 않음** (`WS_EX_TOOLWINDOW`)
   - **클릭해도 다른 창의 포커스를 뺏지 않음** (`WS_EX_NOACTIVATE`)
2. **앱 아이콘**
   - 설정 파일의 앱 목록을 아이콘으로 표시 (`.exe`, `.lnk`, Store 앱의 `shell:AppsFolder\...` 지원)
   - 클릭하면 실행 (`Process.Start` + `UseShellExecute = true`)
   - 마우스를 올리면 툴팁으로 앱 이름 표시
3. **설정 파일**
   - 위치: `%APPDATA%\DockBar\config.json`
   - 내용: 앱 목록(이름, 경로, 인자), 아이콘 크기, 자동 시작 여부
   - 처음 실행할 때 기본 설정 파일 자동 생성
4. **중복 실행 방지** ★
   - 이름 있는 `Mutex`(예: `Local\DockBar.SingleInstance`)로 확인
   - 이미 실행 중이면 새로 실행된 쪽은 바로 종료
5. **Windows 시작 시 자동 실행** ★
   - `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`에 등록 (관리자 권한 불필요)
   - **exe 경로가 바뀌지 않도록** 고정 위치에 배포: `%LOCALAPPDATA%\DockBar\DockBar.exe` (Prowler처럼 경로가 깨지는 문제 방지)
   - 앱이 시작될 때마다 Run 키의 경로가 현재 exe와 같은지 확인하고 다르면 갱신
6. **트레이 아이콘 또는 우클릭 메뉴**
   - 메뉴: 설정 파일 열기, 설정 다시 불러오기, 자동 시작 켜기/끄기, 종료

#### 1단계 완료 기준
- [ ] 재부팅 후 로그인하면 독이 자동으로 뜬다
- [ ] exe를 여러 번 실행해도 독은 하나만 보인다
- [ ] 아이콘을 클릭하면 해당 앱이 실행된다
- [ ] 독을 클릭해도 작업 중인 창의 포커스가 유지된다
- [ ] 독이 작업 표시줄과 Alt+Tab에 나타나지 않는다

### 2단계 — 쓸 만한 수준 (나중에, 세션 1.5~2회 분량)

- 고해상도 아이콘 추출 (`IShellItemImageFactory`, 48~256px)
- 탐색기에서 파일이나 바로가기를 독에 **드래그 앤 드롭**해서 추가
- 드래그로 아이콘 순서 변경
- 우클릭으로 아이콘 삭제
- 마우스를 올리면 아이콘 확대 애니메이션
- 다중 모니터와 DPI 대응 (Per-Monitor V2)
- 중복 실행 시 기존 독을 앞으로 가져오기 (Named Pipe 등으로 알림)

### 3단계 — 선택 (필요하면)

- 실행 중인 앱 표시 (아이콘 아래 점)
- 자동 숨김
- 전체 화면 앱(게임, 영상)에서는 자동으로 숨기기
- 설정 화면 UI (위치, 크기, 테마)

## 5. 프로젝트 구조 (안)

```
dock-bar/
├─ SPEC.md
├─ DockBar.sln
└─ src/DockBar/
   ├─ DockBar.csproj          # net8.0-windows, UseWPF
   ├─ App.xaml(.cs)           # 시작점: 단일 인스턴스 확인, 자동 시작 갱신
   ├─ MainWindow.xaml(.cs)    # 독 창 UI
   ├─ Models/DockItem.cs      # 앱 항목 (이름, 경로, 인자)
   ├─ Services/
   │  ├─ ConfigService.cs     # config.json 읽기/쓰기
   │  ├─ SingleInstance.cs    # Mutex 처리
   │  ├─ AutoStart.cs         # Run 레지스트리 등록/해제
   │  ├─ IconService.cs       # 아이콘 추출
   │  └─ Launcher.cs          # 앱 실행
   └─ Native/Win32.cs         # P/Invoke 선언 모음
```

코드 작성 원칙: 나중에 사용자가 직접 수정할 수 있도록 **파일을 작게 나누고, 한국어 주석으로 "왜 이렇게 했는지"를 남긴다**.

## 6. 빌드와 배포

```powershell
# 개발 중 실행
dotnet run --project src/DockBar

# 배포용 단일 exe 생성
dotnet publish src/DockBar -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish

# 고정 위치로 복사 (자동 시작 경로가 깨지지 않도록)
Copy-Item publish\DockBar.exe "$env:LOCALAPPDATA\DockBar\DockBar.exe"
```

`--self-contained false`면 exe가 수 MB로 작지만, 실행하는 PC에 .NET 8 Desktop Runtime이 있어야 한다. 다른 PC에 배포하려면 `--self-contained true`(약 70MB 이상)를 쓴다.

## 7. 전환 계획

1. 1단계 완료 후 Prowler의 시작프로그램 바로가기 비활성화
   (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Prowler Dock Bar.lnk`, 원본 백업은 세션 임시 폴더에 있었음)
2. 며칠 사용해 보고 문제없으면 Prowler 제거

## 8. 새 세션 시작용 프롬프트

```
D:\myproject\dock-bar\SPEC.md 를 읽고 1단계(MVP)를 구현해줘.
.NET 8 SDK 설치부터 진행하고, 완료 기준 체크리스트로 검증해줘.
```
