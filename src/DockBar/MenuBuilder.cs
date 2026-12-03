using System.Windows.Controls;
using DockBar.Models;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 독 우클릭 메뉴(WPF)와 트레이 메뉴(WinForms)를 같은 항목으로 만든다.
/// 항목을 추가하려면 Entries()에 넣기만 하면 두 메뉴에 모두 반영된다.
/// 모니터 목록처럼 상황에 따라 바뀌는 내용이 있어서, 메뉴는 열 때마다 새로 만든다.
/// </summary>
internal static class MenuBuilder
{
    /// <param name="OnClick">하위 메뉴만 있는 항목이면 null</param>
    /// <param name="IsChecked">체크 표시 여부</param>
    /// <param name="Children">하위 메뉴 (null 원소 = 구분선)</param>
    public record Entry(string Text, Action? OnClick = null, bool IsChecked = false, IReadOnlyList<Entry?>? Children = null);

    private static readonly int[] TransparencySteps = { 0, 15, 30, 50, 70, 100 };

    /// <param name="target">우클릭한 아이콘 (아이콘 밖이거나 트레이면 null)</param>
    /// <returns>null 원소는 구분선</returns>
    public static List<Entry?> Entries(DockItem? target)
    {
        var app = App.Current;
        var cfg = app.Config;
        var list = new List<Entry?>();

        // 앱 추가 (아이콘에서 우클릭했으면 그 아이콘 뒤에 들어간다)
        list.Add(new Entry("파일 추가…", () => app.AddFilesFromDialog(target)));
        list.Add(new Entry("폴더 추가…", () => app.AddFoldersFromDialog(target)));
        list.Add(new Entry("구분선 추가", () => app.AddSeparator(target)));
        if (target != null)
            list.Add(new Entry(target.Separator ? "이 구분선 제거" : $"'{target.Name}' 독에서 제거", () => app.RemoveItem(target)));
        // 어디서 우클릭하든(테두리·트레이 포함) 쓸 수 있는 제거 목록
        if (cfg.Items.Count > 0)
        {
            var remove = cfg.Items
                .Select(item => (Entry?)new Entry(DisplayName(item), () => app.RemoveItem(item)))
                .ToList();
            list.Add(new Entry("제거", Children: remove));
        }
        list.Add(null);

        // 위치: 모니터 + 가장자리
        var position = new List<Entry?>();
        var screens = DockPlacement.OrderedScreens();
        int currentMonitor = cfg.Monitor >= 1 && cfg.Monitor <= screens.Count ? cfg.Monitor : 1;
        for (int i = 0; i < screens.Count; i++)
        {
            int number = i + 1;
            var b = screens[i].Bounds;
            string label = $"모니터 {number}{(screens[i].Primary ? " (주 모니터)" : "")}  {b.Width}×{b.Height}";
            position.Add(new Entry(label, () => app.SetMonitor(number), number == currentMonitor));
        }
        position.Add(null);
        foreach (var (edge, label) in new[] { (DockEdge.Top, "위"), (DockEdge.Bottom, "아래"), (DockEdge.Left, "왼쪽"), (DockEdge.Right, "오른쪽") })
            position.Add(new Entry(label, () => app.SetEdge(edge), cfg.Edge == edge));
        list.Add(new Entry("위치", Children: position));

        // 배경 투명도
        var transparency = TransparencySteps
            .Select(p => (Entry?)new Entry(p switch { 0 => "0% (불투명)", 100 => "100% (아이콘만)", _ => $"{p}%" },
                () => app.SetTransparency(p), cfg.Transparency == p))
            .ToList();
        list.Add(new Entry("배경 투명도", Children: transparency));

        list.Add(new Entry("자동 숨김", app.ToggleAutoHide, cfg.AutoHide));
        list.Add(null);
        list.Add(new Entry("설정 파일 열기", app.OpenConfigFile));
        list.Add(new Entry("설정 다시 불러오기", app.ReloadConfig));
        list.Add(null);
        list.Add(new Entry("Windows 시작 시 자동 실행", app.ToggleAutoStart, app.IsAutoStartEnabled));
        list.Add(null);
        list.Add(new Entry("종료", app.Quit));
        return list;
    }

    /// <summary>제거 목록에 보일 이름. 구분선은 앞뒤 앱 이름을 붙여 어느 구분선인지 알 수 있게.</summary>
    private static string DisplayName(DockItem item)
    {
        if (!item.Separator)
            return string.IsNullOrWhiteSpace(item.Name) ? item.Path : item.Name;

        var items = App.Current.Config.Items;
        int i = items.IndexOf(item);
        string before = i > 0 ? DisplayNameOrDash(items[i - 1]) : "처음";
        string after = i < items.Count - 1 ? DisplayNameOrDash(items[i + 1]) : "끝";
        return $"── 구분선 ({before} | {after})";

        static string DisplayNameOrDash(DockItem x) => x.Separator ? "구분선" : x.Name;
    }

    // ── WPF (독 우클릭) ─────────────────────────────────────────

    public static ContextMenu BuildWpfMenu(DockItem? target)
    {
        var menu = new ContextMenu();
        foreach (var entry in Entries(target)) menu.Items.Add(ToWpf(entry));
        return menu;
    }

    private static Control ToWpf(Entry? entry)
    {
        if (entry == null) return new Separator();

        var item = new MenuItem { Header = entry.Text, IsChecked = entry.IsChecked };
        if (entry.Children != null)
            foreach (var child in entry.Children) item.Items.Add(ToWpf(child));
        if (entry.OnClick != null)
            item.Click += (_, _) => SafeRun(entry.OnClick);
        return item;
    }

    // ── WinForms (트레이) ───────────────────────────────────────

    public static System.Windows.Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Opening += (_, e) =>
        {
            menu.Items.Clear();
            foreach (var entry in Entries(null)) menu.Items.Add(ToWinForms(entry));
            // 항목이 0개인 상태에서 열리면 WinForms가 기본으로 취소(Cancel=true)하므로 되돌린다.
            e.Cancel = false;
        };
        return menu;
    }

    private static System.Windows.Forms.ToolStripItem ToWinForms(Entry? entry)
    {
        if (entry == null) return new System.Windows.Forms.ToolStripSeparator();

        var item = new System.Windows.Forms.ToolStripMenuItem(entry.Text) { Checked = entry.IsChecked };
        if (entry.Children != null)
            foreach (var child in entry.Children) item.DropDownItems.Add(ToWinForms(child));
        if (entry.OnClick != null)
            item.Click += (_, _) => SafeRun(entry.OnClick);
        return item;
    }

    private static void SafeRun(Action action)
    {
        try { action(); }
        catch (Exception ex) { App.ShowError("메뉴 동작 중 오류가 발생했습니다.", ex); }
    }
}
