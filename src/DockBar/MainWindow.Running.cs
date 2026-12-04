using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DockBar.Models;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 실행 중인 앱 표시: 아이콘 아래 작은 점.
/// 독이 보이는 동안만 1.5초마다 확인하고, 나타나는 순간 한 번 바로 확인한다.
/// (숨어 있을 때는 아무도 안 보니 확인하지 않는다 → CPU 절약)
/// </summary>
public partial class MainWindow
{
    private static readonly TimeSpan RunningRefreshInterval = TimeSpan.FromSeconds(1.5);

    private readonly RunningAppTracker _runningTracker = new();
    private readonly Dictionary<DockItem, FrameworkElement> _runningDots = new();
    private DispatcherTimer? _runningTimer;
    private bool _isRefreshingRunning;

    private void InitRunningIndicator()
    {
        _runningTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = RunningRefreshInterval };
        _runningTimer.Tick += (_, _) => { if (_isShown) RefreshRunning(); };
        _runningTimer.Start();
    }

    /// <summary>아이콘 아래에 붙일 점. 처음엔 숨겨 두고 RefreshRunning에서 켠다.</summary>
    private FrameworkElement CreateRunningDot(DockItem item)
    {
        var dot = new Ellipse
        {
            Width = 4,
            Height = 4,
            Fill = Brushes.White,
            // 밝은 배경(투명도 높을 때)에서도 보이도록 옅은 테두리
            Stroke = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)),
            StrokeThickness = 0.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            // 버튼 안쪽 여백(6px) 자리에 들어가도록 아이콘 아래로 살짝 내린다
            Margin = new Thickness(0, 0, 0, -5),
            Visibility = Visibility.Hidden,
            IsHitTestVisible = false,
        };
        _runningDots[item] = dot;
        return dot;
    }

    private async void RefreshRunning()
    {
        if (_isRefreshingRunning) return; // 이전 확인이 아직 안 끝났으면 건너뜀
        _isRefreshingRunning = true;
        try
        {
            var items = _config.Items.ToList();
            var running = await Task.Run(() => _runningTracker.FindRunning(items));
            foreach (var (item, dot) in _runningDots)
                dot.Visibility = running.Contains(item) ? Visibility.Visible : Visibility.Hidden;
        }
        catch (Exception)
        {
            // 감지에 실패해도 독 사용에는 지장이 없으므로 점만 갱신하지 않는다.
        }
        finally
        {
            _isRefreshingRunning = false;
        }
    }
}
