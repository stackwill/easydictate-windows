using EasyDictate.Core;
using System.IO;
using System.Text.Json;

namespace EasyDictate.App;

public static class SafeSettingsLoader
{
    public static AppSettings Load(AppPaths paths, out ClientErrorReport? warning)
    {
        warning = null;
        try
        {
            return AppSettings.Load(paths.SettingsFile);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            try
            {
                var backup = Path.Combine(paths.RootDirectory,
                    $"settings-unreadable-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.json");
                if (File.Exists(paths.SettingsFile))
                {
                    File.Move(paths.SettingsFile, backup, true);
                }
            }
            catch
            {
                // The app can still run with defaults if Windows will not let us preserve the bad file.
            }
            warning = ClientError.Capture(paths, "Reading saved settings", exception);
            return new AppSettings();
        }
    }
}
