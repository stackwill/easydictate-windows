using EasyDictate.Core;
using System.IO;
using System.Text.RegularExpressions;

namespace EasyDictate.App;

internal static class AppLog
{
    private static readonly object Sync = new();
    private const long MaximumLogBytes = 2 * 1024 * 1024;

    public static void Verbose(AppPaths paths, AppSettings settings, string message)
    {
        if (settings.VerboseDebugLogging)
        {
            Write(paths, "DEBUG", message);
        }
    }

    public static void Info(AppPaths paths, string message) => Write(paths, "INFO", message);

    public static void Error(AppPaths paths, string reference, string operation, Exception exception)
    {
        Write(paths, "ERROR",
            $"Reference={reference}; Operation={Sanitize(operation)}{Environment.NewLine}{Sanitize(exception.ToString())}");
    }

    public static string Sanitize(string value)
    {
        var sanitized = Regex.Replace(value, @"(?i)\bBearer\s+[^\s,;]+", "Bearer [REDACTED]");
        sanitized = Regex.Replace(sanitized, @"(?i)\bgsk_[a-z0-9_-]+", "[REDACTED-GROQ-KEY]");
        sanitized = Regex.Replace(sanitized, @"(?i)\bsk-or-[a-z0-9_-]+", "[REDACTED-OPENROUTER-KEY]");
        return sanitized;
    }

    private static void Write(AppPaths paths, string level, string message)
    {
        try
        {
            lock (Sync)
            {
                paths.EnsureCreated();
                RotateIfNeeded(paths.LogFile);
                File.AppendAllText(paths.LogFile, $"{DateTimeOffset.UtcNow:O} [{level}] {Sanitize(message)}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never interrupt dictation.
        }
    }

    private static void RotateIfNeeded(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length < MaximumLogBytes)
        {
            return;
        }

        File.Move(path, path + ".previous", true);
    }
}
