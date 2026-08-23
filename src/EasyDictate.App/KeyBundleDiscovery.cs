using EasyDictate.Core;
using System.IO;

namespace EasyDictate.App;

internal static class KeyBundleDiscovery
{
    private const long MaximumCandidateBytes = 1024 * 1024;

    public static string? FindNewestInDownloads()
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(downloads))
        {
            return null;
        }

        try
        {
            return new DirectoryInfo(downloads)
                .EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                .Where(file => file.Length is > 0 and <= MaximumCandidateBytes)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(100)
                .Select(file => file.FullName)
                .FirstOrDefault(ApiKeyBundle.IsBundle);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
