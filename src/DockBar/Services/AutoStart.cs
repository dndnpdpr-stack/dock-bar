using Microsoft.Win32;

namespace DockBar.Services;

/// <summary>
/// Windows 로그인 시 자동 실행. HKCU\...\Run 은 관리자 권한 없이 쓸 수 있고,
/// MSIX의 StartupTask처럼 패키지 제약도 없다.
/// </summary>
internal static class AutoStart
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DockBar";

    /// <summary>배포 고정 위치. 이 경로는 버전이 바뀌어도 변하지 않으므로 Run 항목이 깨지지 않는다.</summary>
    public static string DeployedExePath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DockBar", "DockBar.exe");

    /// <summary>지금 실행 중인 exe 경로. (단일 파일 배포에서도 실제 exe 경로가 나온다)</summary>
    public static string CurrentExePath => Environment.ProcessPath ?? "";

    /// <summary>Run 키에 들어있는 명령. 없으면 null.</summary>
    public static string? GetRegisteredCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) as string;
    }

    public static bool IsEnabled => GetRegisteredCommand() != null;

    /// <summary>현재 exe를 Run 키에 등록한다. 이미 같은 값이면 쓰지 않는다.</summary>
    public static void Enable()
    {
        // 경로에 공백이 있을 수 있으므로 따옴표로 감싼다.
        string command = $"\"{CurrentExePath}\"";
        if (GetRegisteredCommand() == command) return;

        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(ValueName, command);
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>
    /// 앱 시작 시 호출. 설정에 맞춰 Run 키를 등록/해제하고, 경로가 현재 exe와 다르면 갱신한다.
    /// </summary>
    public static void Sync(bool shouldEnable)
    {
#if DEBUG
        // dotnet run(디버그 빌드)으로 실행할 때 bin\Debug 경로가 Run 키에 등록되면
        // 개발 폴더를 지우거나 옮겼을 때 자동 실행이 깨진다. 그래서 Release 빌드에서만 자동 갱신한다.
        return;
#else
        if (shouldEnable) Enable();
        else Disable();
#endif
    }
}
