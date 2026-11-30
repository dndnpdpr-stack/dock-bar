using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using DockBar.Native;
using DockBar.Services;
using Microsoft.Win32;

namespace DockBar;

/// <summary>독 위치: 설정한 모니터의 설정한 가장자리 가운데.</summary>
public partial class MainWindow
{
    /// <summary>화면 가장자리와의 간격 (논리 px).</summary>
    private const double EdgeMargin = 4;

    private void InitPlacement()
    {
        // 아이콘 개수·방향이 바뀌어 창 크기가 달라지면 다시 가운데로
        SizeChanged += (_, _) => PositionDock();
        // 작업 표시줄 위치/크기 변경 → 작업 영역이 바뀜
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        // 모니터 연결/해제, 해상도·배율 변경
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private void CleanupPlacement()
    {
        // SystemEvents는 static 이벤트라 해제하지 않으면 창이 메모리에서 사라지지 않는다.
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    /// <summary>설정의 모니터·가장자리에 맞춰 창을 옮긴다.</summary>
    private void PositionDock()
    {
        if (_hwnd == IntPtr.Zero) return;

        Win32.GetWindowRect(_hwnd, out var rect);
        var screen = DockPlacement.GetScreen(_config.Monitor);
        int margin = (int)Math.Round(EdgeMargin * VisualTreeHelper.GetDpi(this).DpiScaleX);
        var pos = DockPlacement.Compute(screen.WorkingArea, _config.Edge, rect.Width, rect.Height, margin);

        if (pos.X != rect.Left || pos.Y != rect.Top)
            Win32.SetWindowPos(_hwnd, IntPtr.Zero, pos.X, pos.Y, 0, 0,
                Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.BeginInvoke(PositionDock);
    }

    // SystemEvents는 별도 스레드에서 올 수 있어서 UI 스레드로 넘긴다.
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(PositionDock);
}
