using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class SetupCodeGenerator
{
    private const string WordListUrl = "https://www.eff.org/files/2016/07/18/eff_large_wordlist.txt";
    private const string ExpectedSha256 = "ADDD35536511597A02FA0A9FF1E5284677B8883B83E986E43F15A3DB996B903E";
    private const int ExpectedWordCount = 7776;
    private const int WordsPerCode = 4;

    public static string Create(string dataDirectory)
    {
        var words = LoadWords(dataDirectory);
        return Create(words);
    }

    private static string Create(string[] words)
    {
        while (true)
        {
            var code = string.Join(' ', Enumerable.Range(0, WordsPerCode)
                .Select(_ => words[RandomNumberGenerator.GetInt32(words.Length)]));
            if (Normalize(code).Length >= 20)
            {
                return code;
            }
        }
    }

    public static void Verify(string dataDirectory)
    {
        var words = LoadWords(dataDirectory);
        var generatedCodes = Enumerable.Range(0, 1_000).Select(_ => Create(words)).ToArray();
        if (generatedCodes.Distinct(StringComparer.Ordinal).Count() != generatedCodes.Length
            || generatedCodes.Any(code => Normalize(code).Length < 20)
            || generatedCodes.Select(code => code.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Any(parts => parts.Length != WordsPerCode || parts.Any(word => Array.BinarySearch(words, word) < 0)))
        {
            throw new InvalidDataException("Setup passphrase generation failed verification.");
        }
    }

    private static string Normalize(string code) => new(code.Where(char.IsAsciiLetterOrDigit).ToArray());

    private static string[] LoadWords(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, "eff_large_wordlist.txt");
        if (!File.Exists(path))
        {
            DownloadVerifiedWordList(path);
        }

        var bytes = File.ReadAllBytes(path);
        var actualHash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!actualHash.Equals(ExpectedSha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The setup wordlist failed its integrity check.");
        }

        var words = Encoding.UTF8.GetString(bytes)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries))
            .Select(parts => parts.Length == 2 ? parts[1] : string.Empty)
            .ToArray();
        if (words.Length != ExpectedWordCount
            || words.Distinct(StringComparer.Ordinal).Count() != ExpectedWordCount
            || words.Any(word => !WordPattern().IsMatch(word)))
        {
            throw new InvalidDataException("The setup wordlist has an invalid format.");
        }
        Array.Sort(words, StringComparer.Ordinal);
        return words;
    }

    private static void DownloadVerifiedWordList(string path)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var bytes = client.GetByteArrayAsync(WordListUrl).GetAwaiter().GetResult();
        var actualHash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!actualHash.Equals(ExpectedSha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The downloaded setup wordlist failed its integrity check.");
        }

        var temporary = path + ".new";
        File.WriteAllBytes(temporary, bytes);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        File.Move(temporary, path, true);
    }

    [GeneratedRegex("^[a-z]{1,9}(-[a-z]{1,9})?$", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
