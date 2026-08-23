using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EasyDictate.Core;

public sealed record ApiKeyBundleSecrets(string GroqApiKey, string OpenRouterApiKey);

public static class ApiKeyBundle
{
    public const string Format = "LesJoyeuxDictate.KeyBundle";
    public const int CurrentVersion = 1;
    public const int PinIterations = 600_000;
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int MaximumBundleBytes = 1024 * 1024;
    private static readonly byte[] AdditionalData = Encoding.UTF8.GetBytes($"{Format}:{CurrentVersion}");

    public static void Create(string path, ApiKeyBundleSecrets secrets, string pin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ValidateSecrets(secrets);
        ValidatePin(pin);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var key = DeriveKey(pin, salt, PinIterations);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(secrets, JsonOptions());
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, AdditionalData);

            var envelope = new BundleEnvelope(
                Format,
                CurrentVersion,
                "PBKDF2-SHA256",
                PinIterations,
                Convert.ToBase64String(salt),
                "AES-256-GCM",
                Convert.ToBase64String(nonce),
                Convert.ToBase64String(tag),
                Convert.ToBase64String(ciphertext));

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, JsonSerializer.Serialize(envelope, JsonOptions()), Encoding.UTF8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(ciphertext);
        }
    }

    public static ApiKeyBundleSecrets Decrypt(string path, string pin)
    {
        ValidatePin(pin);
        var envelope = ReadEnvelope(path);
        ValidateEnvelope(envelope);

        var salt = Decode(envelope.Salt, SaltSize, "salt");
        var nonce = Decode(envelope.Nonce, NonceSize, "nonce");
        var tag = Decode(envelope.Tag, TagSize, "authentication tag");
        var ciphertext = Decode(envelope.Ciphertext, null, "encrypted payload");
        var key = DeriveKey(pin, salt, envelope.Iterations);
        var plaintext = new byte[ciphertext.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, AdditionalData);
            var secrets = JsonSerializer.Deserialize<ApiKeyBundleSecrets>(plaintext, JsonOptions())
                ?? throw new InvalidDataException("The setup file does not contain API keys.");
            ValidateSecrets(secrets);
            return secrets;
        }
        catch (CryptographicException exception)
        {
            throw new InvalidDataException("The PIN is incorrect or the setup file has been changed.", exception);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The encrypted setup data is invalid.", exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(ciphertext);
        }
    }

    public static bool IsBundle(string path)
    {
        try
        {
            var envelope = ReadEnvelope(path);
            return envelope.Format == Format && envelope.Version == CurrentVersion;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return false;
        }
    }

    public static string RandomExtension() => "." + Convert.ToHexString(RandomNumberGenerator.GetBytes(5)).ToLowerInvariant();

    private static BundleEnvelope ReadEnvelope(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length <= 0 || info.Length > MaximumBundleBytes)
        {
            throw new InvalidDataException("This is not a valid Les Joyeux Dictate setup file.");
        }

        return JsonSerializer.Deserialize<BundleEnvelope>(File.ReadAllText(path, Encoding.UTF8), JsonOptions())
            ?? throw new InvalidDataException("This is not a valid Les Joyeux Dictate setup file.");
    }

    private static void ValidateEnvelope(BundleEnvelope envelope)
    {
        if (envelope.Format != Format
            || envelope.Version != CurrentVersion
            || envelope.Kdf != "PBKDF2-SHA256"
            || envelope.Iterations != PinIterations
            || envelope.Cipher != "AES-256-GCM")
        {
            throw new InvalidDataException("This setup file uses an unsupported format.");
        }
    }

    private static byte[] Decode(string value, int? expectedLength, string field)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            if ((expectedLength is not null && bytes.Length != expectedLength) || bytes.Length == 0)
            {
                throw new InvalidDataException($"The setup file has an invalid {field}.");
            }
            return bytes;
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException($"The setup file has an invalid {field}.", exception);
        }
    }

    private static byte[] DeriveKey(string pin, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, KeySize);

    private static void ValidatePin(string pin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pin);
        if (pin.Length < 6)
        {
            throw new ArgumentException("Use a PIN or passphrase containing at least 6 characters.", nameof(pin));
        }
    }

    private static void ValidateSecrets(ApiKeyBundleSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (string.IsNullOrWhiteSpace(secrets.GroqApiKey) || string.IsNullOrWhiteSpace(secrets.OpenRouterApiKey))
        {
            throw new ArgumentException("Both API keys are required.", nameof(secrets));
        }
    }

    private static JsonSerializerOptions JsonOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private sealed record BundleEnvelope(
        [property: JsonPropertyName("format")] string Format,
        [property: JsonPropertyName("version")] int Version,
        [property: JsonPropertyName("kdf")] string Kdf,
        [property: JsonPropertyName("iterations")] int Iterations,
        [property: JsonPropertyName("salt")] string Salt,
        [property: JsonPropertyName("cipher")] string Cipher,
        [property: JsonPropertyName("nonce")] string Nonce,
        [property: JsonPropertyName("tag")] string Tag,
        [property: JsonPropertyName("ciphertext")] string Ciphertext);
}
