using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using DockBar.Models;
using DockBar.Services;

namespace DockBar;

/// <summary>
/// 시작점. 순서: 중복 실행 확인 → 설정 읽기 → 자동 시작 경로 갱신 → 독/트레이 표시.
/// 메뉴 동작(설정 열기/다시 읽기/자동 시작/종료)도 여기 모아서 독 우클릭 메뉴와 트레이 메뉴가 같이 쓴다.
/// </summary>
public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private MainWindow? _dock;
    private TrayIcon? _tray;

    public AppConfig Config { get; private set; } = new();

    public static new App Current => (App)Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // ① 중복 실행 방지: 이미 독이 떠 있으면 그 독을 앞으로 불러내고, 이쪽은 아무것도 만들지 않고 종료.
        _singleInstance = new SingleInstance();
        if (!_singleInstance.IsFirst)
        {
            SingleInstance.NotifyFirstInstance();
            Shutdown();
            return;
        }

        // 예상 못한 예외로 독이 통째로 사라지지 않도록 UI 스레드 예외는 알리고 계속 실행.
        DispatcherUnhandledException += (_, args) =>
        {
            ShowError("예상하지 못한 오류가 발생했습니다.", args.Exception);
            args.Handled = true;
        };

        // ② 설정 읽기 (없으면 기본값 생성)
        Config = LoadConfigOrDefault();

        // ③ 자동 시작: 설정대로 Run 키 등록/해제, exe 경로가 바뀌었으면 갱신
        TrySyncAutoStart();

        // ④ 화면 표시
        _dock = new MainWindow();
        _dock.Apply(Config);
        _dock.Show();

        _tray = new TrayIcon();

        // ⑤ exe를 또 실행하면(바탕화면 바로가기 등) 이 독을 앞으로 불러낸다
        _singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(() => _dock?.Reveal()));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    // ── 메뉴 동작 ───────────────────────────────────────────────

    public void OpenConfigFile()
    {
        if (!File.Exists(ConfigService.ConfigPath)) ConfigService.Save(Config);
        // .json에 연결된 프로그램이 없는 PC도 있어서 항상 있는 메모장으로 연다.
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{ConfigService.ConfigPath}\"") { UseShellExecute = true })?.Dispose();
    }

    public void ReloadConfig()
    {
        try
        {
            Config = ConfigService.Load();
        }
        catch (JsonException ex)
        {
            ShowError("config.json 형식이 올바르지 않아 이전 설정을 유지합니다.", ex);
            return;
        }
        TrySyncAutoStart();
        _dock?.Apply(Config);
    }

    /// <summary>설정 하나를 바꾸고 저장 → 독에 즉시 반영. 메뉴의 위치/투명도/자동 숨김이 모두 이걸 쓴다.</summary>
    private void UpdateConfig(Action<AppConfig> change)
    {
        change(Config);
        ConfigService.Save(Config);
        _dock?.Apply(Config);
    }

    public void SetMonitor(int number) => UpdateConfig(c => c.Monitor = number);
    public void SetEdge(DockEdge edge) => UpdateConfig(c => c.Edge = edge);
    public void SetTransparency(int percent) => UpdateConfig(c => c.Transparency = percent);
    public void ToggleAutoHide() => UpdateConfig(c => c.AutoHide = !c.AutoHide);

    public void RemoveItem(DockItem item) => UpdateConfig(c => c.Items.Remove(item));

    /// <summary>독 안에서 끌어서 순서 바꾸기.</summary>
    public void MoveItem(DockItem item, int newIndex) => UpdateConfig(c =>
    {
        if (!c.Items.Remove(item)) return;
        c.Items.Insert(Math.Clamp(newIndex, 0, c.Items.Count), item);
    });

    /// <summary>파일 선택 창으로 추가. after(우클릭한 아이콘)가 있으면 그 뒤에, 없으면 맨 끝에.</summary>
    public void AddFilesFromDialog(DockItem? after)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "독에 추가할 프로그램 / 파일 선택",
            Filter = "프로그램 및 바로가기 (*.exe;*.lnk;*.url;*.bat;*.cmd)|*.exe;*.lnk;*.url;*.bat;*.cmd|모든 파일 (*.*)|*.*",
            Multiselect = true,
            // false여야 .lnk를 골랐을 때 대상 exe가 아니라 바로가기 자체가 등록된다
            // (바로가기에 들어 있는 인자·작업 폴더·아이콘이 그대로 유지됨)
            DereferenceLinks = false,
            // 설치된 앱의 바로가기가 모여 있는 시작 메뉴 폴더에서 시작
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        };
        if (ShowDialogOverDock(() => dialog.ShowDialog(_dock!)) == true)
            AddItems(dialog.FileNames, InsertIndexAfter(after));
    }

    /// <summary>폴더 선택 창으로 추가.</summary>
    public void AddFoldersFromDialog(DockItem? after)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "독에 추가할 폴더 선택",
            Multiselect = true,
        };
        if (ShowDialogOverDock(() => dialog.ShowDialog(_dock!)) == true)
            AddItems(dialog.FolderNames, InsertIndexAfter(after));
    }

    /// <summary>구분선 추가. after(우클릭한 항목)가 있으면 그 뒤에, 없으면 맨 끝에.</summary>
    public void AddSeparator(DockItem? after)
    {
        int index = InsertIndexAfter(after);
        UpdateConfig(c => c.Items.Insert(index, new DockItem { Name = "구분선", Separator = true }));
    }

    private int InsertIndexAfter(DockItem? after) =>
        after != null && Config.Items.IndexOf(after) is int i and >= 0 ? i + 1 : Config.Items.Count;

    /// <summary>선택 창이 열려 있는 동안 독이 자동 숨김으로 사라지지 않게 붙잡아 둔다.</summary>
    private bool? ShowDialogOverDock(Func<bool?> show)
    {
        if (_dock != null) _dock.HoldVisible = true;
        try { return show(); }
        finally { if (_dock != null) _dock.HoldVisible = false; }
    }

    /// <summary>끌어다 놓은 파일들을 index 위치에 추가. 이미 있는 경로는 건너뛴다.</summary>
    public void AddItems(IEnumerable<string> paths, int index)
    {
        UpdateConfig(c =>
        {
            index = Math.Clamp(index, 0, c.Items.Count);
            foreach (string path in paths)
            {
                bool exists = c.Items.Any(i => string.Equals(
                    Launcher.ExpandPath(i.Path), path, StringComparison.OrdinalIgnoreCase));
                if (exists) continue;

                c.Items.Insert(index++, new DockItem { Name = GuessName(path), Path = path });
            }
        });
    }

    /// <summary>
    /// 표시 이름 추측. exe는 파일 속성의 "파일 설명"(예: chrome.exe → Google Chrome),
    /// 그 외는 확장자를 뺀 파일 이름. 마음에 안 들면 config.json에서 name을 고치면 된다.
    /// </summary>
    private static string GuessName(string path)
    {
        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                string? desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (!string.IsNullOrWhiteSpace(desc)) return desc.Trim();
            }
            catch (FileNotFoundException) { /* 아래 기본 규칙 */ }
        }

        string name = Directory.Exists(path)
            ? Path.GetFileName(path.TrimEnd('\\'))
            : Path.GetFileNameWithoutExtension(path);
        return string.IsNullOrEmpty(name) ? path : name; // "C:\" 같은 드라이브는 경로 그대로
    }

    public bool IsAutoStartEnabled => Config.AutoStart;

    public void ToggleAutoStart()
    {
        Config.AutoStart = !Config.AutoStart;
        ConfigService.Save(Config);

        // 메뉴에서 직접 켜고 끈 경우는 디버그 빌드에서도 즉시 반영한다 (사용자가 명시적으로 원한 것이므로).
        try
        {
            if (Config.AutoStart) AutoStart.Enable();
            else AutoStart.Disable();
        }
        catch (Exception ex)
        {
            ShowError("자동 시작 설정을 바꾸지 못했습니다.", ex);
        }

        if (Config.AutoStart && !string.Equals(AutoStart.CurrentExePath, AutoStart.DeployedExePath, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(
                $"현재 exe가 고정 배포 위치가 아닌 곳에서 실행 중입니다.\n\n현재: {AutoStart.CurrentExePath}\n권장: {AutoStart.DeployedExePath}\n\n" +
                "이 폴더를 옮기거나 지우면 자동 시작이 동작하지 않습니다.",
                "Dock Bar", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void Quit() => Shutdown();

    // ── 내부 ────────────────────────────────────────────────────

    private static AppConfig LoadConfigOrDefault()
    {
        try
        {
            return ConfigService.Load();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // 설정이 깨져도 독은 떠야 메뉴로 설정 파일을 열어 고칠 수 있다. 파일은 덮어쓰지 않는다.
            ShowError("config.json을 읽지 못했습니다. 빈 독으로 시작합니다.\n트레이 메뉴 > 설정 파일 열기로 고친 뒤 '설정 다시 불러오기'를 누르세요.", ex);
            return new AppConfig();
        }
    }

    private void TrySyncAutoStart()
    {
        try { AutoStart.Sync(Config.AutoStart); }
        catch (Exception ex) { ShowError("자동 시작 등록에 실패했습니다.", ex); }
    }

    public static void ShowError(string message, Exception ex) =>
        MessageBox.Show($"{message}\n\n{ex.Message}", "Dock Bar", MessageBoxButton.OK, MessageBoxImage.Error);
}
