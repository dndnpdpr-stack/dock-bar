using System.Diagnostics;
using System.IO;
using DockBar.Models;

namespace DockBar.Services;

/// <summary>독 아이콘 클릭 시 앱 실행.</summary>
internal static class Launcher
{
    public static void Launch(DockItem item)
    {
        string path = ExpandPath(item.Path);

        var psi = new ProcessStartInfo
        {
            // UseShellExecute = true 여야 .lnk, shell:AppsFolder, 문서 파일 등을
            // 탐색기에서 더블클릭한 것과 똑같이 실행할 수 있다.
            UseShellExecute = true,
            FileName = path,
            Arguments = item.Arguments ?? "",
        };

        // exe를 직접 실행할 때 작업 폴더를 exe 위치로 맞춘다.
        // (안 그러면 DockBar의 작업 폴더를 물려받아 상대 경로로 파일을 찾는 앱이 오작동할 수 있다)
        if (File.Exists(path))
            psi.WorkingDirectory = Path.GetDirectoryName(path) ?? "";

        Process.Start(psi)?.Dispose();
    }

    /// <summary>%WINDIR% 같은 환경 변수를 펼친다.</summary>
    public static string ExpandPath(string path) => Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
}
