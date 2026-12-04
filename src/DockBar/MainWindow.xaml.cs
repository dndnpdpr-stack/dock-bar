using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DockBar.Models;
using DockBar.Native;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 독 창. 기능별로 파일을 나눴다.
///  - MainWindow.xaml.cs          : 아이콘 표시, 클릭 실행, 우클릭 메뉴, 창 스타일 (이 파일)
///  - MainWindow.Placement.cs     : 모니터/가장자리 위치
///  - MainWindow.AutoHide.cs      : 자동 숨김
///  - MainWindow.DragDrop.cs      : 파일 끌어다 놓아 추가
/// </summary>
public partial class MainWindow : Window
{
    private AppConfig _config = new();
    private IntPtr _hwnd;

    /// <summary>현재 열려 있는 우클릭 메뉴. 열려 있는 동안은 자동 숨김을 하지 않는다.</summary>
    private ContextMenu? _openMenu;

    private bool IsVertical => _config.Edge is DockEdge.Left or DockEdge.Right;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        MouseRightButtonUp += OnRightClick;
        InitPlacement();
        InitDragDrop();
        InitReorder();
        InitRunningIndicator();
    }

    /// <summary>설정 전체(위치·투명도·아이콘·자동 숨김)를 적용한다. 설정이 바뀔 때마다 호출.</summary>
    public void Apply(AppConfig config)
    {
        _config = config;

        // 배경 투명도: 아이콘은 그대로 두고 배경색의 알파값만 바꾼다.
        int transparency = Math.Clamp(config.Transparency, 0, 100);
        byte alpha = (byte)Math.Round(255 * (100 - transparency) / 100.0);
        DockBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, 0x20, 0x20, 0x20));

        // 좌/우 가장자리면 세로로 쌓는다.
        ItemsPanel.Orientation = IsVertical ? Orientation.Vertical : Orientation.Horizontal;
        DockBorder.Padding = IsVertical ? new Thickness(4, 6, 4, 6) : new Thickness(6, 4, 6, 4);

        _runningTracker.ClearCache(); // 바로가기 대상 등이 바뀌었을 수 있으므로 다시 해석
        RenderItems();
        PositionDock();
        ApplyAutoHide();
    }

    /// <summary>
    /// 모니터를 옮겨 배율이 바뀌면 아이콘을 새 픽셀 크기로 다시 받아야 선명하다.
    /// 주의: DpiChanged "이벤트"를 구독하면 안 된다. 자식 요소에서 올라오는(버블링) 이벤트까지 받는데,
    /// 아이콘을 새로 만들면 새 자식마다 DpiChanged가 발생해 → 다시 그리기 → 무한 반복으로 창이 뜨지 않는다.
    /// 이 재정의 메서드는 창 자신의 배율이 바뀔 때만 호출된다.
    /// </summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (oldDpi.DpiScaleX != newDpi.DpiScaleX) RenderItems();
    }

    private void RenderItems()
    {
        ItemsPanel.Children.Clear();
        _runningDots.Clear();

        if (_config.Items.Count == 0)
        {
            ItemsPanel.Children.Add(new TextBlock
            {
                Text = "여기에 파일을 끌어다 놓거나\n우클릭 → 설정 파일 열기",
                Foreground = Brushes.White,
                Margin = new Thickness(10, 8, 10, 8),
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
            });
            return;
        }

        // 실제 픽셀 크기로 아이콘을 받아야 고DPI 화면에서 흐려지지 않는다.
        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int pixelSize = (int)Math.Ceiling(_config.IconSize * dpiScale);

        foreach (var item in _config.Items)
            ItemsPanel.Children.Add(item.Separator
                ? CreateSeparator(item, _config.IconSize)
                : CreateButton(item, _config.IconSize, pixelSize));

        RefreshRunning(); // 새로 만든 아이콘의 실행 중 점을 바로 채운다
    }

    /// <summary>
    /// 아이콘 묶음 사이의 구분선. 눈에 보이는 선은 1px이지만, 우클릭으로 제거할 수 있게
    /// 투명한 배경으로 마우스가 잡히는 폭(12px)을 넉넉히 둔다.
    /// </summary>
    private FrameworkElement CreateSeparator(DockItem item, int iconSize)
    {
        double length = iconSize * 0.7;
        var line = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
            Width = IsVertical ? length : 1,
            Height = IsVertical ? 1 : length,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        return new Border
        {
            Background = Brushes.Transparent, // 투명이라도 배경이 있어야 마우스 우클릭을 받는다
            Width = IsVertical ? double.NaN : 12,
            Height = IsVertical ? 12 : double.NaN,
            Margin = IsVertical ? new Thickness(0, 2, 0, 2) : new Thickness(2, 0, 2, 0),
            Child = line,
            Tag = item,
        };
    }

    private Button CreateButton(DockItem item, int iconSize, int pixelSize)
    {
        string path = Launcher.ExpandPath(item.Path);
        string name = string.IsNullOrWhiteSpace(item.Name) ? System.IO.Path.GetFileNameWithoutExtension(path) : item.Name;

        UIElement content;
        var icon = IconService.GetIcon(path, pixelSize);
        if (icon != null)
        {
            content = new Image { Source = icon, Width = iconSize, Height = iconSize };
            RenderOptions.SetBitmapScalingMode(content, BitmapScalingMode.HighQuality);
        }
        else
        {
            // 아이콘을 못 얻으면(경로 오타 등) 이름 첫 글자로 대신 표시해 어떤 항목인지는 알 수 있게.
            content = new Border
            {
                Width = iconSize, Height = iconSize, CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x80, 0x80)),
                Child = new TextBlock
                {
                    Text = name.Length > 0 ? name[..1].ToUpperInvariant() : "?",
                    Foreground = Brushes.White, FontSize = iconSize * 0.45, FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }

        // 아이콘 + 실행 중 점(아이콘 아래)을 겹쳐 놓는다
        var stack = new Grid();
        stack.Children.Add(content);
        stack.Children.Add(CreateRunningDot(item));

        var button = new Button
        {
            Content = stack,
            ToolTip = name,
            Style = (Style)FindResource("DockButton"),
            Margin = IsVertical ? new Thickness(0, 3, 0, 3) : new Thickness(3, 0, 3, 0),
            Tag = item,
        };
        button.Click += OnItemClick;
        return button;
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DockItem item }) return;
        try
        {
            Launcher.Launch(item);
        }
        catch (Exception ex)
        {
            App.ShowError($"'{item.Name}'을(를) 실행하지 못했습니다.\n경로: {item.Path}", ex);
        }
    }

    // ── 우클릭 메뉴 ─────────────────────────────────────────────

    private void OnRightClick(object sender, MouseButtonEventArgs e)
    {
        // 아이콘(또는 구분선) 위에서 눌렀으면 그 항목의 "제거" 메뉴도 보여준다.
        DockItem? target = null;
        for (var d = e.OriginalSource as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is FrameworkElement { Tag: DockItem item }) { target = item; break; }
        }

        // 모니터 목록 등이 바뀔 수 있어서 메뉴는 열 때마다 새로 만든다.
        var menu = MenuBuilder.BuildWpfMenu(target);
        PlaceMenuOutsideDock(menu, e.GetPosition(this));

        // 왜 메뉴를 활성화하나:
        // WPF 메뉴는 "마우스 캡처"로 바깥 클릭을 감지해 닫히는데, Windows는 비활성 프로그램의 캡처에는
        // 커서가 자기 창 위에 있을 때만 입력을 준다. 독은 NOACTIVATE라 늘 비활성이므로,
        // 그대로 두면 다른 곳을 클릭해도 메뉴가 안 닫힌다. (Windows 트레이 메뉴도 같은 방법을 쓴다)
        // 방금 우클릭을 받은 프로세스라서 SetForegroundWindow가 허용된다.
        IntPtr previous = Win32.GetForegroundWindow();
        menu.Opened += (_, _) =>
        {
            if (PresentationSource.FromVisual(menu) is HwndSource src)
                Win32.SetForegroundWindow(src.Handle);
        };
        menu.Closed += (_, _) =>
        {
            _openMenu = null;
            // 메뉴 항목 선택이나 Esc로 닫힌 경우 포커스가 아직 독 쪽에 남아 있으니 원래 창에 돌려준다.
            // 다른 창을 클릭해서 닫힌 경우는 이미 그 창이 포커스를 가졌으므로 건드리지 않는다.
            // 메뉴 동작이 띄운 대화상자(#32770, 예: 오류 메시지)가 있으면 그것도 건드리지 않는다.
            Dispatcher.BeginInvoke(() =>
            {
                IntPtr fg = Win32.GetForegroundWindow();
                bool focusLeftOnDock = fg == IntPtr.Zero || (Win32.IsOwnWindow(fg) && Win32.GetClassName(fg) != "#32770");
                if (focusLeftOnDock && previous != IntPtr.Zero) Win32.SetForegroundWindow(previous);
            });
        };

        _openMenu = menu;
        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <summary>
    /// 메뉴를 독과 겹치지 않게 독 바깥쪽(화면 안쪽 방향)에, 우클릭한 지점에 맞춰 연다.
    /// 왜: 독은 "항상 위"라서 메뉴가 독과 겹치면 겹친 부분이 독 뒤에 가려지고,
    /// 그 위치의 마우스 입력이 메뉴가 아니라 독으로 가서 메뉴가 "바깥 클릭"으로 판단해 닫혀 버렸다.
    /// (화면 밖으로 나가면 WPF가 알아서 반대쪽으로 뒤집는다)
    /// </summary>
    private void PlaceMenuOutsideDock(ContextMenu menu, Point click)
    {
        const double gap = 4;
        menu.PlacementTarget = this;
        switch (_config.Edge)
        {
            case DockEdge.Bottom:
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                menu.HorizontalOffset = click.X;
                menu.VerticalOffset = -gap;
                break;
            case DockEdge.Left:
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Right;
                menu.HorizontalOffset = gap;
                menu.VerticalOffset = click.Y;
                break;
            case DockEdge.Right:
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Left;
                menu.HorizontalOffset = -gap;
                menu.VerticalOffset = click.Y;
                break;
            default: // Top
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.HorizontalOffset = click.X;
                menu.VerticalOffset = gap;
                break;
        }
    }

    // ── 창 스타일 ───────────────────────────────────────────────

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        // TOOLWINDOW: 작업 표시줄·Alt+Tab에서 숨김 / NOACTIVATE: 클릭해도 포커스를 뺏지 않음
        int style = Win32.GetExStyle(_hwnd);
        style |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
        style &= ~Win32.WS_EX_APPWINDOW;
        Win32.SetExStyle(_hwnd, style);

        // NOACTIVATE 스타일에 더해, 마우스 클릭으로 활성화되려는 순간도 명시적으로 거절한다.
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);

        PositionDock();
        InitAutoHide();
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(Win32.MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        CleanupPlacement();
        StopAutoHide();
        base.OnClosed(e);
    }
}
