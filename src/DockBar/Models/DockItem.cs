namespace DockBar.Models;

/// <summary>독에 표시되는 앱 하나.</summary>
public class DockItem
{
    /// <summary>툴팁에 보일 이름.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 실행 대상. 다음 형식을 지원한다.
    ///  - exe 경로:        C:\Windows\explorer.exe
    ///  - 바로가기:        C:\...\Google Chrome.lnk
    ///  - 폴더/문서:       D:\myproject
    ///  - Store 앱:        shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App
    /// %LOCALAPPDATA% 같은 환경 변수도 쓸 수 있다.
    /// Store 앱 ID는 PowerShell에서 Get-StartApps 로 확인할 수 있다.
    /// </summary>
    public string Path { get; set; } = "";

    /// <summary>실행 인자 (선택).</summary>
    public string? Arguments { get; set; }

    /// <summary>
    /// true면 앱이 아니라 아이콘 사이의 구분선. 예: 오피스 | 개발 | 도구 처럼 묶어서 보기 위해.
    /// 설정 파일에는 구분선일 때만 기록된다.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Separator { get; set; }
}

/// <summary>독이 붙는 화면 가장자리.</summary>
public enum DockEdge { Top, Bottom, Left, Right }

/// <summary>config.json 전체 구조. 새 항목을 추가하면 기존 파일에도 기본값으로 자동 추가된다.</summary>
public class AppConfig
{
    /// <summary>아이콘 한 변의 크기(px, WPF 논리 단위).</summary>
    public int IconSize { get; set; } = 40;

    /// <summary>Windows 로그인 시 자동 실행 여부.</summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>독을 띄울 모니터. 1 = 주 모니터, 2부터는 나머지 모니터를 왼쪽→오른쪽 순서로. 없는 번호면 주 모니터.</summary>
    public int Monitor { get; set; } = 1;

    /// <summary>독이 붙는 가장자리: top / bottom / left / right</summary>
    public DockEdge Edge { get; set; } = DockEdge.Top;

    /// <summary>자동 숨김. 켜면 평소엔 숨어 있다가 마우스가 가장자리에 머물면 나타난다.</summary>
    public bool AutoHide { get; set; } = true;

    /// <summary>자동 숨김: 마우스가 가장자리에 이 시간(ms) 이상 머물러야 나타난다. (지나가기만 할 때 튀어나오지 않게)</summary>
    public int ShowDelayMs { get; set; } = 300;

    /// <summary>자동 숨김: 마우스가 독을 벗어난 뒤 이 시간(ms)이 지나면 숨는다.</summary>
    public int HideDelayMs { get; set; } = 700;

    /// <summary>배경 투명도(%). 0 = 불투명, 100 = 완전 투명(아이콘만 보임).</summary>
    public int Transparency { get; set; } = 30;

    public List<DockItem> Items { get; set; } = new();
}
