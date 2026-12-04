using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DockBar.Native;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 자동 숨김 + "항상 위" 유지.
///  - 숨김 상태: 창은 그대로 두고 완전히 투명하게 + 마우스 통과(WS_EX_TRANSPARENT).
///    창을 아예 Hide()하지 않는 이유: 숨긴 동안에도 크기 계산이 유지되고, 다시 보일 때 포커스 문제가 생기지 않는다.
///  - 마우스가 가장자리 감지 영역에 ShowDelayMs 이상 머물면 나타나고,
///    독 영역을 벗어나 HideDelayMs가 지나면 숨는다.
/// 마우스 감지는 0.1초마다 커서 위치를 확인하는 방식. 숨은 창은 마우스 이벤트를 못 받기 때문.
/// </summary>
public partial class MainWindow
{
    /// <summary>감지 띠 두께 (논리 px).</summary>
    private const double HotZoneThickness = 6;

    /// <summary>감지 띠를 독 길이보다 양옆으로 이만큼(논리 px) 더 넓게.</summary>
    private const double HotZoneSideSlack = 40;

    /// <summary>독이 보이는 동안, 독 바깥으로 이만큼(논리 px)은 벗어나도 "독 위에 있음"으로 친다.</summary>
    private const double KeepVisibleSlack = 12;

    /// <summary>보이는 동안 "항상 위"를 다시 지정하는 간격.</summary>
    private static readonly TimeSpan TopmostRefresh = TimeSpan.FromSeconds(1);

    /// <summary>처음 실행했을 때 독이 있다는 걸 알 수 있게 잠깐 보여주는 시간.</summary>
    private static readonly TimeSpan StartupGrace = TimeSpan.FromSeconds(1.5);

    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(150));

    private DispatcherTimer? _autoHideTimer;
    private bool _isShown = true;
    private DateTime? _enteredAt;   // 감지 영역에 들어온 시각 (숨김 상태)
    private DateTime? _leftAt;      // 독을 벗어난 시각 (보임 상태)
    private DateTime _lastTopmost = DateTime.MinValue;

    /// <summary>true인 동안은 숨지 않는다. (예: 파일 선택 창이 열려 있을 때)</summary>
    public bool HoldVisible { get; set; }

    private void InitAutoHide()
    {
        _autoHideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        _autoHideTimer.Tick += (_, _) => OnAutoHideTick();
        _leftAt = DateTime.Now + StartupGrace - TimeSpan.FromMilliseconds(_config.HideDelayMs);
        // 자동 숨김을 꺼도 "항상 위" 유지를 위해 타이머는 계속 돈다.
        _autoHideTimer.Start();
        ApplyAutoHide();
    }

    private void StopAutoHide() => _autoHideTimer?.Stop();

    /// <summary>설정이 바뀌었을 때: 자동 숨김을 끄면 즉시 보이게.</summary>
    private void ApplyAutoHide()
    {
        if (_autoHideTimer == null) return; // 창이 아직 만들어지기 전
        if (!_config.AutoHide) ShowDock();
    }

    private void OnAutoHideTick()
    {
        var now = DateTime.Now;
        CheckReorderReleasedOutside();

        // 메뉴·선택 창이 열려 있을 때는 독을 다시 올리지 않는다. 올리면 독이 메뉴를 덮어 버린다.
        if (_isShown && _openMenu == null && !HoldVisible && now - _lastTopmost >= TopmostRefresh) EnsureTopmost();
        if (!_config.AutoHide) return;

        if (!Win32.GetCursorPos(out var cursor)) return;
        Win32.GetWindowRect(_hwnd, out var dock);
        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;

        if (_isShown)
        {
            // 메뉴·파일 선택 창이 열려 있거나 파일을 끌고 있는 중에는 숨지 않는다.
            bool keep = dock.Inflate((int)(KeepVisibleSlack * scale)).Contains(cursor)
                        || _openMenu != null || _isDragOver || HoldVisible || IsReordering;
            if (keep) { _leftAt = null; return; }

            _leftAt ??= now;
            if (now - _leftAt >= TimeSpan.FromMilliseconds(_config.HideDelayMs)) HideDock();
        }
        else
        {
            var screen = DockPlacement.GetScreen(_config.Monitor);
            var zones = DockPlacement.HotZones(screen.WorkingArea, screen.Bounds, _config.Edge, dock,
                Math.Max(1, (int)Math.Round(HotZoneThickness * scale)), (int)Math.Round(HotZoneSideSlack * scale));
            if (!zones.Any(z => z.Contains(cursor))) { _enteredAt = null; return; }

            // 그냥 지나가는 마우스에 튀어나오지 않도록 잠깐 머물러야 나타난다.
            _enteredAt ??= now;
            if (now - _enteredAt >= TimeSpan.FromMilliseconds(_config.ShowDelayMs)) ShowDock();
        }
    }

    /// <summary>
    /// "항상 위"를 다시 지정한다. Topmost 플래그가 켜져 있어도 겹침 순서에서 일반 창 아래로
    /// 밀려나는 경우가 있어서(바탕화면 보기 등), 나타날 때와 보이는 동안 주기적으로 맨 위로 올린다.
    /// NOACTIVATE라 포커스는 바뀌지 않는다.
    /// </summary>
    private void EnsureTopmost()
    {
        _lastTopmost = DateTime.Now;
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    /// <summary>exe를 또 실행했을 때 독이 보이는 시간 (자동 숨김일 때, 마우스를 대지 않아도).</summary>
    private static readonly TimeSpan RevealDuration = TimeSpan.FromSeconds(2.5);

    /// <summary>
    /// 기존 독을 앞으로 불러낸다 (중복 실행 시). 숨어 있으면 나타나고, 맨 위로 올라오고,
    /// 테두리를 한 번 반짝여 어디 있는지 알려 준다.
    /// </summary>
    public void Reveal()
    {
        ShowDock();
        EnsureTopmost();
        // 자동 숨김이면 RevealDuration 동안은 마우스가 없어도 보이게 ("벗어난 시각"을 미래로 잡는다)
        _leftAt = DateTime.Now + RevealDuration - TimeSpan.FromMilliseconds(_config.HideDelayMs);
        FlashBorder();
    }

    private void FlashBorder()
    {
        var color = Color.FromArgb(0xFF, 0x4C, 0x9A, 0xFF);
        var brush = new SolidColorBrush(color);
        DockBorder.BorderBrush = brush;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(
            Color.FromArgb(0, color.R, color.G, color.B), new Duration(TimeSpan.FromSeconds(1.5)))
        {
            BeginTime = TimeSpan.FromSeconds(0.4),
        });
    }

    private void ShowDock()
    {
        _enteredAt = null;
        _leftAt = null;
        if (_isShown) return;
        _isShown = true;

        SetClickThrough(false);
        EnsureTopmost();
        RefreshRunning(); // 숨어 있는 동안은 확인을 쉬었으므로 나타나는 순간 바로 갱신
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, FadeDuration));
    }

    private void HideDock()
    {
        _enteredAt = null;
        _leftAt = null;
        if (!_isShown) return;
        _isShown = false;

        // 사라지는 애니메이션 도중에도 클릭이 아래 창으로 가도록 먼저 통과시킨다.
        SetClickThrough(true);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, FadeDuration));
    }

    private void SetClickThrough(bool enable)
    {
        int style = Win32.GetExStyle(_hwnd);
        style = enable ? style | Win32.WS_EX_TRANSPARENT : style & ~Win32.WS_EX_TRANSPARENT;
        Win32.SetExStyle(_hwnd, style);
    }
}
