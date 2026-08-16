using System.Text.Json;

namespace EasyDictate.Core;

public sealed record DictationSession(
    string Id,
    DateTimeOffset CreatedAt,
    string AudioPath,
    string RawTranscript,
    string? PolishedTranscript,
    string? Error);

public sealed class SessionStore(AppPaths paths)
{
    public string NewAudioPath()
    {
        paths.EnsureCreated();
        return Path.Combine(paths.HistoryDirectory, $"{NewId()}.wav");
    }

    public async Task SaveAsync(DictationSession session, CancellationToken cancellationToken = default)
    {
        paths.EnsureCreated();
        var directory = Path.Combine(paths.HistoryDirectory, session.Id);
        Directory.CreateDirectory(directory);
        var sessionAudio = Path.Combine(directory, "recording.wav");
        if (File.Exists(session.AudioPath) && !Path.GetFullPath(session.AudioPath).Equals(Path.GetFullPath(sessionAudio), StringComparison.OrdinalIgnoreCase))
        {
            File.Move(session.AudioPath, sessionAudio, true);
        }

        await File.WriteAllTextAsync(Path.Combine(directory, "raw.txt"), session.RawTranscript, cancellationToken);
        if (session.PolishedTranscript is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "polished.txt"), session.PolishedTranscript, cancellationToken);
        }

        if (session.Error is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "error.txt"), session.Error, cancellationToken);
        }

        var metadata = session with { AudioPath = sessionAudio };
        await File.WriteAllTextAsync(
            Path.Combine(directory, "session.json"),
            JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
    }

    public void Trim(int maximumSessions)
    {
        if (!Directory.Exists(paths.HistoryDirectory) || maximumSessions < 1)
        {
            return;
        }

        foreach (var directory in new DirectoryInfo(paths.HistoryDirectory)
                     .EnumerateDirectories()
                     .OrderByDescending(item => item.CreationTimeUtc)
                     .Skip(maximumSessions))
        {
            directory.Delete(true);
        }
    }

    public static string NewId() => $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"[..31];
}
