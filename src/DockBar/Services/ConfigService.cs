using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DockBar.Models;

namespace DockBar.Services;

/// <summary>%APPDATA%\DockBar\config.json 읽기/쓰기.</summary>
internal static class ConfigService
{
    public static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DockBar");

    public static string ConfigPath => Path.Combine(ConfigDir, "config.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip, // 사용자가 // 주석을 달아도 읽히게
        AllowTrailingCommas = true,                     // 손으로 고치다 생기는 끝 쉼표 허용
        // 한글 이름이 \uXXXX 로 저장되지 않고 그대로 보이게
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // DockEdge를 숫자(0,1..)가 아니라 "top" 같은 글자로 저장/읽기
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        // "arguments": null 처럼 값이 없는 항목은 파일에 쓰지 않는다 (파일을 짧고 읽기 쉽게)
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>설정을 읽는다. 파일이 없으면 기본 설정을 만들어 저장한 뒤 돌려준다.</summary>
    /// <exception cref="JsonException">JSON 문법이 틀렸을 때</exception>
    public static AppConfig Load()
    {
        if (!File.Exists(ConfigPath))
        {
            var config = CreateDefault();
            Save(config);
            return config;
        }

        string json = File.ReadAllText(ConfigPath);
        var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();

        // 버전이 올라가며 새 설정 항목이 생겼는데 파일에 없으면, 사용자가 존재를 알 수 있게 기본값으로 채워 다시 저장.
        // (항목이 다 있으면 저장하지 않는다 → 사용자가 단 주석이 불필요하게 지워지지 않음)
        if (HasMissingKeys(json)) Save(loaded);
        return loaded;
    }

    private static bool HasMissingKeys(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        var present = doc.RootElement.EnumerateObject()
            .Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return typeof(AppConfig).GetProperties().Any(p => !present.Contains(p.Name));
    }

    public static void Save(AppConfig config)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(config, JsonOptions));
    }

    /// <summary>처음 실행용 기본 설정. 어느 PC에나 있는 앱 위주로, 없는 것은 넣지 않는다.</summary>
    private static AppConfig CreateDefault()
    {
        var config = new AppConfig();
        config.Items.Add(new DockItem { Name = "파일 탐색기", Path = @"%WINDIR%\explorer.exe" });
        config.Items.Add(new DockItem { Name = "메모장", Path = @"shell:AppsFolder\Microsoft.WindowsNotepad_8wekyb3d8bbwe!App" });
        config.Items.Add(new DockItem { Name = "계산기", Path = @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" });

        string chrome = @"%ProgramData%\Microsoft\Windows\Start Menu\Programs\Google Chrome.lnk";
        if (File.Exists(Environment.ExpandEnvironmentVariables(chrome)))
            config.Items.Add(new DockItem { Name = "Chrome", Path = chrome });

        return config;
    }
}
