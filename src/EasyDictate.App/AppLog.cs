using EasyDictate.Core;
using System.IO;

namespace EasyDictate.App;

internal static class AppLog
{
    private static readonly object Sync = new();

    public static void Verbose(AppPaths paths, AppSettings settings, string message)
    {
        if (settings.VerboseDebugLogging)
        {
            Write(paths, "DEBUG", message);
        }
    }

    public static void Error(AppPaths paths, Exception exception)
    {
        Write(paths, "ERROR", exception.ToString());
    }

    private static void Write(AppPaths paths, string level, string message)
    {
        try
        {
            lock (Sync)
            {
                paths.EnsureCreated();
                File.AppendAllText(paths.LogFile, $"{DateTimeOffset.UtcNow:O} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never interrupt dictation.
        }
    }
}
