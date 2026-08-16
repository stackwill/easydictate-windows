using System.Text.Json;

namespace EasyDictate.Core;

public sealed record AppSettings
{
    public string GroqModel { get; init; } = "whisper-large-v3";
    public string GrammarModel { get; init; } = "google/gemini-2.5-flash";
    public string Language { get; init; } = "en";
    public string VocabularyHint { get; init; } = string.Empty;
    public bool PolishGrammar { get; init; } = true;
    public bool PasteAutomatically { get; init; } = true;
    public int HistoryLimit { get; init; } = 100;
    public string UpdateFeedUrl { get; init; } = "https://updates.example.invalid/easydictate/EasyDictate.appinstaller";

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions())
            ?? new AppSettings();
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
