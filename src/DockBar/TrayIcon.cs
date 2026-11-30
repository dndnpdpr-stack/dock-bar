using System.Windows;

namespace DockBar;

/// <summary>
/// 알림 영역(트레이) 아이콘. 독 아이콘이 0개이거나 독이 다른 창에 가려져도 메뉴에 접근할 수 있게 한다.
/// WPF에는 트레이 아이콘이 없어서 WinForms NotifyIcon을 쓴다 (.NET 기본 포함, 외부 라이브러리 아님).
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;

    public TrayIcon()
    {
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "Dock Bar",
            Icon = LoadIcon(),
            ContextMenuStrip = MenuBuilder.BuildTrayMenu(),
            Visible = true,
        };
    }

    private static System.Drawing.Icon LoadIcon()
    {
        // 프로젝트에 Resource로 포함한 ico를 읽는다. 실패하면 Windows 기본 앱 아이콘.
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DockBar.ico"));
            if (info != null)
            {
                using var stream = info.Stream;
                return new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
            }
        }
        catch (Exception) { /* 아래 기본 아이콘 사용 */ }
        return System.Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        // Visible=false를 하지 않으면 종료 후에도 마우스를 올릴 때까지 트레이에 유령 아이콘이 남는다.
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }
}
