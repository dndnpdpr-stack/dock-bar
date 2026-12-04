using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace DockBar.Native;

/// <summary>
/// 실행 중인 앱 감지용 Win32 선언 (프로세스 경로, Store 앱 ID, 바로가기 대상).
/// </summary>
internal static partial class Win32
{
    // ── 프로세스 ────────────────────────────────────────────────
    /// <summary>
    /// 경로·앱 ID 조회에 필요한 최소 권한. 이 권한은 관리자 권한으로 실행된 프로세스에도 대부분 열린다.
    /// (Process.MainModule은 더 큰 권한이 필요해서 관리자 프로세스에서 실패한다)
    /// </summary>
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder exeName, ref uint size);

    /// <summary>Store 앱 프로세스의 앱 ID (예: Microsoft.WindowsCalculator_8wekyb3d8bbwe!App). 일반 앱이면 0이 아닌 값 반환.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    public static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder appUserModelId);

    // ── 창 ─────────────────────────────────────────────────────
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")]
    public static extern IntPtr FindWindow(string? className, string? windowName);

    // ── MSI "광고된(advertised)" 바로가기 ───────────────────────
    // Office 2013 같은 MSI 설치 프로그램의 바로가기는 대상이 실제 exe가 아니라
    // C:\Windows\Installer\...\xlicons.exe 같은 아이콘 파일로 보인다. 실제 exe 경로는 MSI에 물어봐야 한다.

    [DllImport("msi.dll", CharSet = CharSet.Unicode, EntryPoint = "MsiGetShortcutTargetW")]
    public static extern uint MsiGetShortcutTarget(string shortcutPath, StringBuilder productCode, StringBuilder featureId, StringBuilder componentCode);

    [DllImport("msi.dll", CharSet = CharSet.Unicode, EntryPoint = "MsiGetComponentPathW")]
    public static extern int MsiGetComponentPath(string productCode, string componentCode, StringBuilder path, ref uint pathLength);

    /// <summary>MsiGetComponentPath 결과: 로컬에 설치되어 있음</summary>
    public const int INSTALLSTATE_LOCAL = 3;

    // ── 일반 바로가기(.lnk) ─────────────────────────────────────
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    public class ShellLink { }

    /// <summary>
    /// IShellLinkW. 첫 메서드(GetPath)만 쓰므로 그 앞까지만 선언한다.
    /// COM 인터페이스는 메서드 "순서"로 호출되므로, 뒤쪽 메서드를 생략해도 앞쪽 것은 안전하다.
    /// </summary>
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    public interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maxPath, IntPtr findData, uint flags);
    }

    /// <summary>바로가기 파일의 대상 경로. 대상이 경로가 아니면(Store 앱 등) null.</summary>
    public static string? GetShortcutTarget(string lnkPath)
    {
        object? link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(lnkPath, 0 /* STGM_READ */);
            var sb = new StringBuilder(1024);
            ((IShellLinkW)link).GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
            return sb.Length > 0 ? sb.ToString() : null;
        }
        catch (Exception ex) when (ex is COMException or FileNotFoundException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
        }
    }
}
