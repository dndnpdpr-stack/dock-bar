using DockBar.Models;
using DockBar.Native;
using Screen = System.Windows.Forms.Screen;

namespace DockBar.Services;

/// <summary>
/// 모니터 선택과 독 위치 계산. 좌표는 모두 실제 픽셀(Win32) 단위.
/// 모니터 목록은 WinForms Screen을 쓴다 (WPF에는 모니터 목록 API가 없다).
/// </summary>
internal static class DockPlacement
{
    /// <summary>
    /// 번호 순서로 정렬한 모니터 목록. 1번 = 주 모니터, 나머지는 왼쪽→오른쪽(같으면 위→아래).
    /// Windows 디스플레이 설정의 번호와는 다를 수 있어서, 메뉴에 해상도를 같이 보여준다.
    /// </summary>
    public static IReadOnlyList<Screen> OrderedScreens() =>
        Screen.AllScreens
            .OrderByDescending(s => s.Primary)
            .ThenBy(s => s.Bounds.Left)
            .ThenBy(s => s.Bounds.Top)
            .ToList();

    /// <summary>설정의 모니터 번호(1부터)에 해당하는 모니터. 없으면(모니터를 뺀 경우 등) 주 모니터.</summary>
    public static Screen GetScreen(int monitorNumber)
    {
        var screens = OrderedScreens();
        return monitorNumber >= 1 && monitorNumber <= screens.Count ? screens[monitorNumber - 1] : screens[0];
    }

    /// <summary>
    /// 작업 영역(작업 표시줄 제외)에서 가장자리 가운데에 붙인 좌상단 좌표.
    /// 작업 표시줄과 같은 쪽에 두어도 작업 표시줄을 덮지 않는다.
    /// </summary>
    public static Win32.POINT Compute(System.Drawing.Rectangle work, DockEdge edge, int width, int height, int margin)
    {
        int centerX = work.Left + (work.Width - width) / 2;
        int centerY = work.Top + (work.Height - height) / 2;
        return edge switch
        {
            DockEdge.Bottom => new() { X = centerX, Y = work.Bottom - height - margin },
            DockEdge.Left => new() { X = work.Left + margin, Y = centerY },
            DockEdge.Right => new() { X = work.Right - width - margin, Y = centerY },
            _ => new() { X = centerX, Y = work.Top + margin },
        };
    }

    /// <summary>
    /// 자동 숨김 상태에서 독을 불러내는 감지 영역 2개 (독이 붙은 가장자리, 독 길이 + 좌우 여유만큼).
    ///  ① 작업 영역 끝의 띠 : 독이 실제로 나타나는 자리
    ///  ② 모니터 맨 끝의 띠 : 마우스를 화면 끝까지 밀어붙였을 때.
    /// 작업 표시줄이 같은 쪽에 있으면 ①과 ② 사이가 작업 표시줄인데, 그 가운데(작업 표시줄 아이콘 위)는
    /// 일부러 비워 둔다. 작업 표시줄 아이콘을 누르려다 독이 튀어나오지 않게.
    /// (작업 표시줄이 없는 쪽이면 ①과 ②가 겹쳐서 하나의 띠가 된다)
    /// </summary>
    public static Win32.RECT[] HotZones(System.Drawing.Rectangle work, System.Drawing.Rectangle bounds,
        DockEdge edge, Win32.RECT dock, int thickness, int sideSlack)
    {
        int l = dock.Left - sideSlack, r = dock.Right + sideSlack, t = dock.Top - sideSlack, b = dock.Bottom + sideSlack;
        return edge switch
        {
            DockEdge.Bottom => new Win32.RECT[]
            {
                new() { Left = l, Right = r, Top = work.Bottom - thickness, Bottom = work.Bottom },
                new() { Left = l, Right = r, Top = bounds.Bottom - thickness, Bottom = bounds.Bottom },
            },
            DockEdge.Left => new Win32.RECT[]
            {
                new() { Left = work.Left, Right = work.Left + thickness, Top = t, Bottom = b },
                new() { Left = bounds.Left, Right = bounds.Left + thickness, Top = t, Bottom = b },
            },
            DockEdge.Right => new Win32.RECT[]
            {
                new() { Left = work.Right - thickness, Right = work.Right, Top = t, Bottom = b },
                new() { Left = bounds.Right - thickness, Right = bounds.Right, Top = t, Bottom = b },
            },
            _ => new Win32.RECT[]
            {
                new() { Left = l, Right = r, Top = work.Top, Bottom = work.Top + thickness },
                new() { Left = l, Right = r, Top = bounds.Top, Bottom = bounds.Top + thickness },
            },
        };
    }
}
