using System.Text.Json;

namespace EasyDictate.Core;

public sealed record AppSettings
{
    public string GroqModel { get; init; } = "whisper-large-v3";
    public string GrammarModel { get; init; } = "google/gemini-2.5-flash";
    public string Language { get; init; } = "en";
    public string CustomSystemPrompt { get; init; } = string.Empty;
    public bool PolishGrammar { get; init; } = true;
    public bool PasteAutomatically { get; init; } = true;
    public bool VerboseDebugLogging { get; init; }
    public int HistoryLimit { get; init; } = 100;
    public string UpdateFeedUrl { get; init; } = "https://updates.example.invalid/easydictate/EasyDictate.appinstaller";

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        var json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions()) ?? new AppSettings();

        // Migrate the original vocabulary field without keeping it in newly saved settings.
        if (string.IsNullOrWhiteSpace(settings.CustomSystemPrompt))
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("VocabularyHint", out var vocabularyHint))
            {
                settings = settings with { CustomSystemPrompt = vocabularyHint.GetString() ?? string.Empty };
            }
        }

        return settings;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions()));
        File.Move(temporary, path, true);
    }

    private static JsonSerializerOptions JsonOptions() => new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };
}
