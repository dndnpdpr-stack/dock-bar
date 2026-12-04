# Dock Bar

Windows 11용 가벼운 앱 독(Dock)입니다. 화면 가장자리에 자주 쓰는 앱 아이콘을 모아 두고, 클릭 한 번으로 실행합니다.

C# / .NET 8 / WPF로 만들었고, 외부 라이브러리를 쓰지 않습니다. 배포 파일은 exe 하나(약 250KB)입니다.

## 주요 기능

- **앱 실행**: `.exe`, 바로가기(`.lnk`), 폴더, Store 앱(`shell:AppsFolder\...`)을 아이콘으로 표시하고 클릭하면 실행
- **앱 추가**: 탐색기에서 파일·바로가기·폴더를 독에 끌어다 놓거나, 우클릭 메뉴의 `파일 추가…` / `폴더 추가…`로 선택
- **자동 숨김**: 평소에는 숨어 있다가 마우스를 가장자리에 잠깐(기본 0.3초) 머물면 나타남. 그냥 지나가면 나타나지 않음
- **위치 선택**: 모니터(1, 2, …) × 가장자리(위 / 아래 / 왼쪽 / 오른쪽)
- **배경 투명도**: 0%(불투명)부터 100%(아이콘만 보임)까지
- **방해하지 않는 창**: 항상 위에 표시되지만 작업 표시줄과 Alt+Tab에는 나타나지 않고, 독을 클릭해도 작업 중인 창의 포커스를 뺏지 않음
- **중복 실행 방지**: 여러 번 실행해도 독은 하나만 뜸. 다시 실행하면 기존 독이 앞으로 나와 테두리를 반짝임
- **실행 중 표시**: 실행 중인 앱은 아이콘 아래에 점 (exe·바로가기·Office MSI 바로가기·Store 앱. 파일 탐색기는 탐색기 창이 열려 있을 때만)
- **Windows 시작 시 자동 실행**: 관리자 권한 없이 `HKCU\...\Run`에 등록. exe 경로가 바뀌면 다음 실행 때 자동으로 고침
- **다중 모니터 / 고DPI**: Per-Monitor V2. 배율이 다른 모니터로 옮겨도 아이콘이 흐려지지 않음

## 설치

### 요구 사항

- Windows 10/11 (x64)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) — 빌드하려면 .NET 8 SDK

```powershell
winget install Microsoft.DotNet.SDK.8
```

### 빌드와 설치 (빌드 스크립트)

```powershell
.\build.ps1 -Install    # 빌드 → 실행 중인 독 종료 → %LOCALAPPDATA%\DockBar 에 복사 → 다시 실행
.\build.ps1             # 가벼운 exe만 빌드 (dist\)
.\build.ps1 -All        # 공유용: 가벼운 exe + 런타임 포함 exe (dist\)
```

| 결과물 (`dist\`) | 크기 | 실행 조건 |
|---|---|---|
| `DockBar-v<버전>-win-x64.exe` | 약 250KB | .NET 8 Desktop Runtime 필요 |
| `DockBar-v<버전>-win-x64-standalone.exe` | 약 70MB | 설치 없이 실행 |

- PowerShell 실행 정책 때문에 `.ps1`이 막히면 `build.cmd`를 쓰세요(인자 동일, 예: `build.cmd -Install`).
- 버전은 `src/DockBar/DockBar.csproj`의 `<Version>`에서 읽습니다.
- `-Install`은 설정 파일(`%APPDATA%\DockBar\config.json`)을 건드리지 않습니다.

처음 실행하면 기본 설정 파일이 만들어지고, 자동 시작이 등록됩니다.

### 다른 사람에게 공유하기

`.\build.ps1 -All`을 실행하면 `dist\`에 공유용 zip이 만들어집니다. 상대 PC에 .NET 8이 없으면 `-standalone.zip`을 주세요.

```
DockBar-v<버전>-win-x64[-standalone].zip
├─ DockBar.exe
├─ install.cmd      %LOCALAPPDATA%\DockBar 에 복사하고 실행 (업데이트도 같은 방법)
├─ uninstall.cmd    독 종료, 자동 시작 해제, 프로그램 삭제 (설정은 남김)
└─ README.txt       설치·사용 안내
```

받은 사람은 **압축을 푼 뒤 `install.cmd`를 더블클릭**하면 됩니다. 서명이 없는 프로그램이라 "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누릅니다.

zip에 들어가는 설치 파일은 `packaging\`에 있습니다. `.cmd` 파일은 첫 줄의 `@chcp 65001`을 지우거나 옮기지 마세요. 한글 메시지가 깨지고 줄이 잘못 읽힙니다.

### 개발 중 실행

```powershell
dotnet run --project src/DockBar
```

Debug 빌드는 자동 시작(Run 레지스트리)을 자동으로 바꾸지 않습니다. 개발 폴더 경로가 자동 시작에 등록되는 것을 막기 위해서입니다.

## 사용법

| 동작 | 방법 |
|---|---|
| 앱 실행 | 아이콘 클릭 |
| 앱 추가 (끌어다 놓기) | 파일·바로가기·폴더를 독에 끌어다 놓기 (자동 숨김 상태라면 가장자리에서 잠깐 머물면 독이 나타남) |
| 앱 추가 (선택 창) | 우클릭 → `파일 추가…` / `폴더 추가…`. 아이콘에서 우클릭하면 그 아이콘 뒤에 추가됨 |
| 앱 제거 | 아이콘 우클릭 → `'이름' 독에서 제거`, 또는 우클릭 → `제거 ▸` 목록에서 선택 |
| 순서 바꾸기 | 아이콘(또는 구분선)을 누른 채 독 안에서 끌어 원하는 자리에 놓기 |
| 구분선 | 우클릭 → `구분선 추가` (아이콘에서 우클릭하면 그 뒤에). 예: 오피스 \| 개발 \| 도구 |
| 위치 / 투명도 / 자동 숨김 | 독 우클릭 또는 트레이 아이콘 우클릭 메뉴 |
| 이름·순서·인자 수정 | 메뉴 → 설정 파일 열기 → 저장 → 설정 다시 불러오기 |
| 종료 | 메뉴 → 종료 |

## 설정 파일

위치: `%APPDATA%\DockBar\config.json`

```jsonc
{
  "iconSize": 40,          // 아이콘 크기 (논리 px)
  "autoStart": true,       // Windows 시작 시 자동 실행
  "monitor": 1,            // 1 = 주 모니터, 2부터는 나머지 모니터를 왼쪽→오른쪽 순서로
  "edge": "top",           // top | bottom | left | right
  "autoHide": true,        // 자동 숨김
  "showDelayMs": 300,      // 가장자리에 이만큼 머물면 나타남
  "hideDelayMs": 700,      // 독을 벗어나고 이만큼 지나면 숨음
  "transparency": 30,      // 배경 투명도 % (0 = 불투명, 100 = 아이콘만)
  "items": [
    { "name": "파일 탐색기", "path": "%WINDIR%\\explorer.exe" },
    { "name": "계산기", "path": "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" },
    { "name": "구분선", "path": "", "separator": true },   // 아이콘 사이 구분선
    { "name": "Chrome", "path": "%ProgramData%\\Microsoft\\Windows\\Start Menu\\Programs\\Google Chrome.lnk" },
    { "name": "프로젝트", "path": "D:\\myproject", "arguments": null }
  ]
}
```

- `//` 주석과 끝 쉼표를 써도 됩니다.
- 경로에 `%LOCALAPPDATA%` 같은 환경 변수를 쓸 수 있습니다.
- Store 앱의 ID는 PowerShell에서 `Get-StartApps`로 확인합니다. 시작 메뉴의 Store 앱은 드래그 앤 드롭으로 추가할 수 없으니, 이 방법으로 직접 넣어 주세요.
- 형식이 틀리면 독은 빈 상태로 뜨고 오류를 알려 줍니다. 파일을 고친 뒤 `설정 다시 불러오기`를 누르세요.

## 프로젝트 구조

```
src/DockBar/
├─ App.xaml(.cs)              시작점: 중복 실행 확인 → 설정 읽기 → 자동 시작 갱신 → 독/트레이 표시, 메뉴 동작
├─ MainWindow.xaml(.cs)       독 창: 아이콘 표시, 클릭 실행, 우클릭 메뉴, 창 스타일
├─ MainWindow.Placement.cs    모니터·가장자리 위치
├─ MainWindow.AutoHide.cs     자동 숨김
├─ MainWindow.DragDrop.cs     드래그 앤 드롭으로 추가
├─ MainWindow.Reorder.cs      독 안에서 끌어 순서 바꾸기
├─ MainWindow.Running.cs      실행 중 표시(점)
├─ MenuBuilder.cs             독 메뉴와 트레이 메뉴를 같은 항목으로 생성
├─ TrayIcon.cs                알림 영역 아이콘
├─ Models/DockItem.cs         설정 구조 (AppConfig, DockItem, DockEdge)
├─ Services/
│  ├─ ConfigService.cs        config.json 읽기/쓰기
│  ├─ SingleInstance.cs       Mutex로 중복 실행 방지
│  ├─ AutoStart.cs            Run 레지스트리 등록/해제
│  ├─ DockPlacement.cs        모니터 선택, 위치·감지 영역 계산
│  ├─ IconService.cs          셸 아이콘 추출 (IShellItemImageFactory)
│  ├─ Launcher.cs             앱 실행
│  └─ RunningAppTracker.cs    실행 중인 앱 찾기
└─ Native/
   ├─ Win32.cs                P/Invoke 선언 (창, 아이콘)
   └─ Win32.Process.cs        P/Invoke 선언 (프로세스, Store 앱 ID, 바로가기 해석)
build.ps1 / build.cmd          빌드·설치·zip 패키징 스크립트
packaging/                     공유용 zip에 들어가는 install.cmd, uninstall.cmd, README.txt
tools/
├─ verify-mvp.ps1             기본 동작 자동 검증
└─ verify-features.ps1        위치·투명도·자동 숨김·드래그 앤 드롭 자동 검증
```

코드에는 "왜 이렇게 했는지"를 한국어 주석으로 남겨 두었습니다. 자세한 요구사항과 단계별 계획은 [SPEC.md](SPEC.md)를 참고하세요.

### 검증 스크립트

```powershell
pwsh -File tools\verify-features.ps1
```

> ⚠️ 검증 스크립트는 **실제 마우스 커서를 움직이고 클릭합니다** (약 1분). 실행하는 동안에는 PC를 사용하지 마세요. `config.json`은 테스트 중에 바뀌었다가 끝나면 원래대로 돌아옵니다.

## 동작 원리 (요약)

- **작업 표시줄 / Alt+Tab에서 숨김**: `WS_EX_TOOLWINDOW`
- **포커스를 뺏지 않음**: `WS_EX_NOACTIVATE`와 `WM_MOUSEACTIVATE → MA_NOACTIVATE`. 우클릭 메뉴가 열려 있는 동안만 메뉴를 활성화해서, 바깥을 클릭하면 메뉴가 닫히게 함
- **자동 숨김**: 창을 감추지 않고 완전히 투명하게 만든 뒤 `WS_EX_TRANSPARENT`로 클릭이 아래 창에 전달되게 함. 0.1초마다 커서 위치를 확인해 가장자리 감지 영역에 머무는지 판단. 감지 영역은 작업 영역 끝과 모니터 맨 끝 두 곳이라, 작업 표시줄과 같은 쪽에 두어도 마우스를 화면 끝까지 내리면 나타남
- **항상 위 유지**: WPF의 숨은 소유자 창을 쓰지 않음(`ShowInTaskbar=True` + `WS_EX_TOOLWINDOW`). 독이 나타날 때와 보이는 동안 1초마다 `HWND_TOPMOST`를 다시 지정
- **중복 실행 방지**: 이름 있는 Mutex `Local\DockBar.SingleInstance`. 나중에 실행된 쪽은 이름 있는 이벤트 `Local\DockBar.Activate`로 기존 독을 불러내고 종료
- **실행 중 표시**: 독이 보이는 동안만 1.5초마다 프로세스 경로(`QueryFullProcessImageName`)와 Store 앱 ID(`GetApplicationUserModelId`)를 비교. MSI 광고 바로가기는 `MsiGetShortcutTarget`으로 실제 exe를 찾음. 런처(.bat 등)가 실제 프로그램을 띄우는 경우는 감지하지 못함
- **위치**: 모니터마다 배율이 달라도 맞도록 실제 픽셀 단위인 Win32 좌표(`SetWindowPos`)로 배치

## 로드맵

- [x] 드래그로 아이콘 순서 바꾸기
- [ ] 마우스를 올리면 아이콘 확대 애니메이션
- [x] 중복 실행 시 기존 독을 앞으로 가져오기
- [x] 실행 중인 앱 표시 (아이콘 아래 점)
- [ ] 전체 화면 앱(게임, 영상)에서 자동 숨김
- [ ] 설정 화면 UI
