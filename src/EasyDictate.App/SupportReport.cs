using EasyDictate.Core;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

namespace EasyDictate.App;

public static class SupportReport
{
    public static string Create(AppPaths paths, AppSettings settings)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var output = Path.Combine(desktop, $"EasyDictate-Support-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        var temporary = Path.Combine(Path.GetTempPath(), "EasyDictate-Support-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            var diagnostics = new
            {
                AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(),
                OperatingSystem = Environment.OSVersion.VersionString,
                Is64BitOperatingSystem = Environment.Is64BitOperatingSystem,
                Runtime = Environment.Version.ToString(),
                settings.GroqModel,
                settings.GrammarModel,
                settings.Language,
                HasVocabularyHint = !string.IsNullOrWhiteSpace(settings.VocabularyHint),
                settings.PolishGrammar,
                settings.PasteAutomatically,
                HasGroqKey = new CredentialStore().Read(CredentialStore.GroqTarget) is not null,
                HasOpenRouterKey = new CredentialStore().Read(CredentialStore.OpenRouterTarget) is not null,
                CreatedAt = DateTimeOffset.Now,
            };
            File.WriteAllText(
                Path.Combine(temporary, "diagnostics.json"),
                JsonSerializer.Serialize(diagnostics, new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(paths.LogFile))
            {
                File.Copy(paths.LogFile, Path.Combine(temporary, "easydictate.log"));
            }
            File.WriteAllText(
                Path.Combine(temporary, "privacy.txt"),
                "This report contains app status and error logs. It does not contain API keys, recordings, or transcript text.\n");
            ZipFile.CreateFromDirectory(temporary, output, CompressionLevel.Optimal, false);
            return output;
        }
        finally
        {
            Directory.Delete(temporary, true);
        }
    }
}
