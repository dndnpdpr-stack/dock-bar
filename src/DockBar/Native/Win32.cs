using System.Runtime.InteropServices;

namespace DockBar.Native;

/// <summary>
/// Win32 API 선언 모음. WPF만으로는 안 되는 것(창 확장 스타일, 셸 아이콘)을 여기서 직접 호출한다.
/// </summary>
internal static partial class Win32
{
    // ── 창 스타일 ────────────────────────────────────────────────
    public const int GWL_EXSTYLE = -20;

    /// <summary>작업 표시줄과 Alt+Tab 목록에서 빠지는 "도구 창" 스타일.</summary>
    public const int WS_EX_TOOLWINDOW = 0x00000080;

    /// <summary>이 스타일이 있으면 작업 표시줄에 강제로 나타나므로 반드시 제거한다.</summary>
    public const int WS_EX_APPWINDOW = 0x00040000;

    /// <summary>클릭해도 활성화(포커스 이동)되지 않는 창.</summary>
    public const int WS_EX_NOACTIVATE = 0x08000000;

    /// <summary>마우스 입력이 창을 통과해 아래 창으로 간다. 자동 숨김 상태에서 보이지 않는 독이 클릭을 가로채지 않게.</summary>
    public const int WS_EX_TRANSPARENT = 0x00000020;

    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;

    // ── 창 위치 / 마우스 위치 ────────────────────────────────────
    // WPF의 Left/Top은 DPI에 따라 단위가 바뀌어 모니터마다 배율이 다르면 계산이 꼬인다.
    // 그래서 위치는 항상 실제 픽셀 단위인 Win32 좌표로 다룬다. (매니페스트에 PerMonitorV2 선언)

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
        public readonly bool Contains(POINT p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;
        public readonly RECT Inflate(int n) => new() { Left = Left - n, Top = Top - n, Right = Right + n, Bottom = Bottom + n };
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X, Y;
    }

    public static readonly IntPtr HWND_TOPMOST = new(-1);

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT point);

    // ── 마우스 버튼 상태 ─────────────────────────────────────────
    public const int VK_LBUTTON = 0x01;
    public const int VK_RBUTTON = 0x02;

    /// <summary>창이 입력을 받지 못하는 상황에서도 지금 버튼이 눌려 있는지 확인할 수 있다 (최상위 비트 = 눌림).</summary>
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    // ── 포커스(포그라운드 창) ────────────────────────────────────
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder className, int maxCount);

    public static string GetClassName(IntPtr hWnd)
    {
        var sb = new System.Text.StringBuilder(256);
        GetClassName(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>이 창이 DockBar 프로세스의 창인지.</summary>
    public static bool IsOwnWindow(IntPtr hWnd)
    {
        GetWindowThreadProcessId(hWnd, out uint pid);
        return pid == (uint)Environment.ProcessId;
    }

    // 64비트에서는 GetWindowLongPtr를 써야 한다. 확장 스타일 값은 32비트 안에 들어가므로 int로 다뤄도 안전.
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public static int GetExStyle(IntPtr hwnd) => (int)GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();

    public static void SetExStyle(IntPtr hwnd, int style) => SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));

    // ── 셸 아이콘 ────────────────────────────────────────────────
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(
        string pszPath, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteObject(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE
    {
        public int cx;
        public int cy;
    }

    [Flags]
    public enum SIIGBF
    {
        ResizeToFit = 0x00,
        BiggerSizeOk = 0x01,
        IconOnly = 0x04,
    }

    /// <summary>
    /// 셸이 보여주는 아이콘을 원하는 크기로 받아오는 인터페이스.
    /// exe, lnk, Store 앱(shell:AppsFolder\...)을 모두 같은 방법으로 처리할 수 있어서 이걸 쓴다.
    /// </summary>
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    public interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
    }
}
