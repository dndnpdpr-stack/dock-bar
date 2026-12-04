using System.Diagnostics;
using System.IO;
using System.Text;
using DockBar.Models;
using DockBar.Native;

namespace DockBar.Services;

/// <summary>
/// 독 항목 중 지금 실행 중인 것을 찾는다 (아이콘 아래 점 표시용).
///
/// 항목 종류별 판단:
///  - .exe              : 같은 경로의 프로세스가 있으면 실행 중
///  - .lnk              : 바로가기가 가리키는 exe로 판단 (MSI 광고 바로가기는 MSI에 실제 exe 경로를 물어봄)
///  - shell:AppsFolder\ : 프로세스의 Store 앱 ID가 같으면 실행 중
///  - 파일 탐색기        : explorer.exe는 작업 표시줄 때문에 항상 떠 있으므로, 탐색기 "창"이 열려 있을 때만
///  - 폴더·문서 등       : 판단하지 않음 (점 없음)
/// 한계: 런처가 실제 프로그램을 띄우고 자신은 바로 끝나는 경우(예: 포터블 앱 런처)는 잡히지 않는다.
///
/// 프로세스 목록을 훑는 작업이라 UI 스레드가 아닌 백그라운드에서 호출해야 한다.
/// </summary>
internal sealed class RunningAppTracker
{
    private enum Kind { None, ExePath, Aumid, ExplorerWindow }

    private readonly record struct Match(Kind Kind, string Key);

    private const string AppsFolderPrefix = @"shell:AppsFolder\";

    private static readonly string ExplorerPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    // 바로가기 해석(COM·MSI 호출)은 느리므로 경로별로 한 번만 한다.
    private readonly Dictionary<string, Match> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    /// <summary>설정이 바뀌면 호출 (바로가기 대상이 바뀌었을 수 있으므로).</summary>
    public void ClearCache()
    {
        lock (_lock) _cache.Clear();
    }

    /// <summary>실행 중인 항목들. 백그라운드 스레드에서 호출.</summary>
    public HashSet<DockItem> FindRunning(IReadOnlyList<DockItem> items)
    {
        var result = new HashSet<DockItem>();
        var targets = items
            .Where(i => !i.Separator)
            .Select(i => (Item: i, Match: Resolve(i.Path)))
            .Where(x => x.Match.Kind != Kind.None)
            .ToList();
        if (targets.Count == 0) return result;

        bool needAumid = targets.Any(t => t.Match.Kind == Kind.Aumid);
        var (paths, aumids) = ScanProcesses(needAumid);
        bool explorerWindowOpen = Win32.FindWindow("CabinetWClass", null) != IntPtr.Zero;

        foreach (var (item, match) in targets)
        {
            bool running = match.Kind switch
            {
                Kind.ExePath => paths.Contains(match.Key),
                Kind.Aumid => aumids.Contains(match.Key),
                Kind.ExplorerWindow => explorerWindowOpen,
                _ => false,
            };
            if (running) result.Add(item);
        }
        return result;
    }

    // ── 항목 → 비교 기준 ─────────────────────────────────────────

    private Match Resolve(string configPath)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(configPath, out var cached)) return cached;
        }
        var match = ResolveUncached(Launcher.ExpandPath(configPath));
        lock (_lock) _cache[configPath] = match;
        return match;
    }

    private static Match ResolveUncached(string path)
    {
        if (path.StartsWith(AppsFolderPrefix, StringComparison.OrdinalIgnoreCase))
            return new Match(Kind.Aumid, path[AppsFolderPrefix.Length..]);

        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            string? target = GetMsiShortcutTarget(path) ?? Win32.GetShortcutTarget(path);
            if (target == null) return default;
            path = Environment.ExpandEnvironmentVariables(target);
        }

        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return default;

        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return default; }

        return string.Equals(full, ExplorerPath, StringComparison.OrdinalIgnoreCase)
            ? new Match(Kind.ExplorerWindow, "")
            : new Match(Kind.ExePath, full);
    }

    /// <summary>MSI 광고 바로가기면 실제 exe 경로, 아니면 null.</summary>
    private static string? GetMsiShortcutTarget(string lnkPath)
    {
        try
        {
            var product = new StringBuilder(39);
            var feature = new StringBuilder(39);
            var component = new StringBuilder(39);
            if (Win32.MsiGetShortcutTarget(lnkPath, product, feature, component) != 0) return null;

            var exe = new StringBuilder(1024);
            uint len = (uint)exe.Capacity;
            int state = Win32.MsiGetComponentPath(product.ToString(), component.ToString(), exe, ref len);
            return state == Win32.INSTALLSTATE_LOCAL && exe.Length > 0 ? exe.ToString() : null;
        }
        catch (DllNotFoundException) { return null; }
    }

    // ── 프로세스 목록 ───────────────────────────────────────────

    private static (HashSet<string> Paths, HashSet<string> Aumids) ScanProcesses(bool needAumid)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var aumids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new StringBuilder(1024);
        var aumidBuffer = new StringBuilder(256);

        foreach (var process in Process.GetProcesses())
        {
            int pid = process.Id;
            process.Dispose();
            if (pid <= 4) continue; // System Idle / System

            IntPtr handle = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (handle == IntPtr.Zero) continue; // 권한 없음(보호된 시스템 프로세스 등) → 건너뜀
            try
            {
                uint size = (uint)buffer.Capacity;
                if (Win32.QueryFullProcessImageName(handle, 0, buffer, ref size))
                    paths.Add(buffer.ToString());

                if (needAumid)
                {
                    uint length = (uint)aumidBuffer.Capacity;
                    if (Win32.GetApplicationUserModelId(handle, ref length, aumidBuffer) == 0)
                        aumids.Add(aumidBuffer.ToString());
                }
            }
            finally
            {
                Win32.CloseHandle(handle);
            }
        }
        return (paths, aumids);
    }
}
