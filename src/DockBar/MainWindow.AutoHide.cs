using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DockBar.Native;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 자동 숨김.
///  - 숨김 상태: 창은 그대로 두고 완전히 투명하게 + 마우스 통과(WS_EX_TRANSPARENT).
///    창을 아예 Hide()하지 않는 이유: 숨긴 동안에도 크기 계산이 유지되고, 다시 보일 때 포커스 문제가 생기지 않는다.
///  - 마우스가 가장자리 감지 영역에 ShowDelayMs 이상 머물면 나타나고,
///    독 영역을 벗어나 HideDelayMs가 지나면 숨는다.
/// 마우스 감지는 0.1초마다 커서 위치를 확인하는 방식. 숨은 창은 마우스 이벤트를 못 받기 때문.
/// </summary>
public partial class MainWindow
{
    /// <summary>감지 영역 두께 (논리 px). 화면 끝에 마우스를 밀어붙이면 들어오는 정도.</summary>
    private const double HotZoneThickness = 3;

    /// <summary>독이 보이는 동안, 독 바깥으로 이만큼(논리 px)은 벗어나도 "독 위에 있음"으로 친다.</summary>
    private const double KeepVisibleSlack = 12;

    /// <summary>처음 실행했을 때 독이 있다는 걸 알 수 있게 잠깐 보여주는 시간.</summary>
    private static readonly TimeSpan StartupGrace = TimeSpan.FromSeconds(1.5);

    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(150));

    private DispatcherTimer? _autoHideTimer;
    private bool _isShown = true;
    private DateTime? _enteredAt;   // 감지 영역에 들어온 시각 (숨김 상태)
    private DateTime? _leftAt;      // 독을 벗어난 시각 (보임 상태)

    private void InitAutoHide()
    {
        _autoHideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        _autoHideTimer.Tick += (_, _) => OnAutoHideTick();
        _leftAt = DateTime.Now + StartupGrace - TimeSpan.FromMilliseconds(_config.HideDelayMs);
        ApplyAutoHide();
    }

    private void StopAutoHide() => _autoHideTimer?.Stop();

    /// <summary>설정이 바뀌었을 때: 자동 숨김을 끄면 즉시 보이게.</summary>
    private void ApplyAutoHide()
    {
        if (_autoHideTimer == null) return; // 창이 아직 만들어지기 전
        if (_config.AutoHide)
        {
            _autoHideTimer.Start();
        }
        else
        {
            _autoHideTimer.Stop();
            ShowDock();
        }
    }

    private void OnAutoHideTick()
    {
        if (!Win32.GetCursorPos(out var cursor)) return;
        Win32.GetWindowRect(_hwnd, out var dock);
        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        var now = DateTime.Now;

        if (_isShown)
        {
            // 메뉴가 열려 있거나 파일을 끌고 있는 중에는 숨지 않는다.
            bool keep = dock.Inflate((int)(KeepVisibleSlack * scale)).Contains(cursor) || _openMenu != null || _isDragOver;
            if (keep) { _leftAt = null; return; }

            _leftAt ??= now;
            if (now - _leftAt >= TimeSpan.FromMilliseconds(_config.HideDelayMs)) HideDock();
        }
        else
        {
            var work = DockPlacement.GetScreen(_config.Monitor).WorkingArea;
            var zone = DockPlacement.HotZone(work, _config.Edge, dock, Math.Max(1, (int)Math.Round(HotZoneThickness * scale)));
            if (!zone.Contains(cursor)) { _enteredAt = null; return; }

            // 그냥 지나가는 마우스에 튀어나오지 않도록 잠깐 머물러야 나타난다.
            _enteredAt ??= now;
            if (now - _enteredAt >= TimeSpan.FromMilliseconds(_config.ShowDelayMs)) ShowDock();
        }
    }

    private void ShowDock()
    {
        _enteredAt = null;
        _leftAt = null;
        if (_isShown) return;
        _isShown = true;

        SetClickThrough(false);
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
