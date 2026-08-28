using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

const string Protocol = "ReallyCool.Setup.v1";
var dataDirectory = Environment.GetEnvironmentVariable("REALLYCOOL_DATA_DIR")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "reallycool-backend");

if (args is ["create-code"] or ["create-code", _])
{
    var hours = args.Length == 2 && int.TryParse(args[1], out var parsed) ? parsed : 24;
    if (hours is < 1 or > 168)
    {
        Console.Error.WriteLine("Expiry must be between 1 and 168 hours.");
        return 2;
    }

    SecureDirectory(dataDirectory);
    var code = new EnrollmentStore(dataDirectory).CreateCode(TimeSpan.FromHours(hours));
    Console.WriteLine(code);
    Console.Error.WriteLine($"Single-use setup code; expires in {hours} hour(s). It cannot be displayed again.");
    return 0;
}

if (args is ["configure"])
{
    SecureDirectory(dataDirectory);
    var groq = ReadSecret("Groq API key: ");
    var openRouter = ReadSecret("OpenRouter API key: ");
    WriteSecret(Path.Combine(dataDirectory, "groq.key"), groq);
    WriteSecret(Path.Combine(dataDirectory, "openrouter.key"), openRouter);
    Console.WriteLine("Provider credentials configured.");
    return 0;
}

if (args is ["configure-stdin"])
{
    SecureDirectory(dataDirectory);
    var groq = Console.ReadLine() ?? string.Empty;
    var openRouter = Console.ReadLine() ?? string.Empty;
    WriteSecret(Path.Combine(dataDirectory, "groq.key"), groq);
    WriteSecret(Path.Combine(dataDirectory, "openrouter.key"), openRouter);
    Console.WriteLine("Provider credentials configured.");
    return 0;
}

if (args is ["promote", var releaseVersion])
{
    PromoteRelease(dataDirectory, releaseVersion);
    Console.WriteLine($"Release {releaseVersion} promoted atomically.");
    return 0;
}

if (args is ["status"])
{
    var store = new EnrollmentStore(dataDirectory);
    Console.WriteLine($"Data directory: {dataDirectory}");
    Console.WriteLine($"Provider credentials: {(SecretsAvailable(dataDirectory) ? "configured" : "missing")}");
    Console.WriteLine($"Unused setup codes: {store.CountAvailable()}");
    return 0;
}

if (args.Length != 0 && args is not ["serve"])
{
    Console.Error.WriteLine("Usage: reallycool-backend [serve|configure|create-code [hours]|status|promote VERSION]");
    return 2;
}

SecureDirectory(dataDirectory);
Directory.CreateDirectory(Path.Combine(dataDirectory, "releases"));

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 16 * 1024;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("setup", context => RateLimitPartition.GetFixedWindowLimiter(
        ClientIdentity(context),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 8,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true,
        }));
});

var app = builder.Build();
var enrollmentStore = new EnrollmentStore(dataDirectory);

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    context.Response.Headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
    await next();
});
app.UseRateLimiter();

app.MapGet("/healthz", () => Results.Json(new
{
    status = "ok",
    enrollmentReady = SecretsAvailable(dataDirectory),
}));

app.MapPost("/api/setup", (SetupRequest request, HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-store";
    if (!SecretsAvailable(dataDirectory)
        || string.IsNullOrWhiteSpace(request.Code)
        || request.Code.Length > 64
        || string.IsNullOrWhiteSpace(request.DevicePublicKey)
        || request.DevicePublicKey.Length > 1024)
    {
        return SetupFailure();
    }

    try
    {
        var clientPublicBytes = Convert.FromBase64String(request.DevicePublicKey);
        using var clientKey = ECDiffieHellman.Create();
        clientKey.ImportSubjectPublicKeyInfo(clientPublicBytes, out var bytesRead);
        if (bytesRead != clientPublicBytes.Length || clientKey.KeySize != 256)
        {
            return SetupFailure();
        }

        var deviceKeyHash = Convert.ToHexString(SHA256.HashData(clientPublicBytes));
        var envelope = enrollmentStore.Redeem(
            NormalizeCode(request.Code),
            deviceKeyHash,
            () => EncryptCredentials(dataDirectory, clientKey.PublicKey));
        return envelope is null ? SetupFailure() : Results.Json(envelope);
    }
    catch (Exception exception) when (exception is FormatException or CryptographicException or JsonException or IOException)
    {
        return SetupFailure();
    }
}).RequireRateLimiting("setup");

app.MapGet("/download", () =>
{
    var path = Path.Combine(dataDirectory, "releases", "Stackwill.LesJoyeuxDictate-win-Setup.exe");
    return File.Exists(path)
        ? Results.File(path, "application/vnd.microsoft.portable-executable", "Les-Joyeux-Dictate-Setup.exe", enableRangeProcessing: true)
        : Results.NotFound();
});

app.MapGet("/updates/{fileName}", (string fileName, HttpContext context) =>
{
    if (!IsSafeReleaseName(fileName))
    {
        return Results.NotFound();
    }

    var path = Path.Combine(dataDirectory, "releases", fileName);
    if (!File.Exists(path))
    {
        return Results.NotFound();
    }

    var immutable = fileName.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase);
    context.Response.Headers.CacheControl = immutable
        ? "public, max-age=31536000, immutable"
        : "no-cache, no-store, must-revalidate";
    return Results.File(path, ContentType(fileName), enableRangeProcessing: true);
});

app.Run();
return 0;

static IResult SetupFailure() => Results.Json(
    new { error = "The setup code is invalid, expired or already used." },
    statusCode: StatusCodes.Status400BadRequest);

static string ClientIdentity(HttpContext context)
{
    var cloudflareAddress = context.Request.Headers["CF-Connecting-IP"].FirstOrDefault();
    return IPAddress.TryParse(cloudflareAddress, out var parsed)
        ? parsed.ToString()
        : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

static SetupEnvelope EncryptCredentials(string directory, ECDiffieHellmanPublicKey clientPublicKey)
{
    var groq = File.ReadAllText(Path.Combine(directory, "groq.key"), Encoding.UTF8).Trim();
    var openRouter = File.ReadAllText(Path.Combine(directory, "openrouter.key"), Encoding.UTF8).Trim();
    if (groq.Length < 10 || openRouter.Length < 10)
    {
        throw new InvalidDataException("Provider credentials are invalid.");
    }

    using var serverKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    var sharedSecret = serverKey.DeriveKeyMaterial(clientPublicKey);
    var salt = RandomNumberGenerator.GetBytes(16);
    var encryptionKey = HKDF.DeriveKey(
        HashAlgorithmName.SHA256,
        sharedSecret,
        32,
        salt,
        Encoding.UTF8.GetBytes(Protocol));
    var nonce = RandomNumberGenerator.GetBytes(12);
    var tag = new byte[16];
    var plaintext = JsonSerializer.SerializeToUtf8Bytes(new CredentialPayload(groq, openRouter));
    var ciphertext = new byte[plaintext.Length];
    try
    {
        using var aes = new AesGcm(encryptionKey, tag.Length);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(Protocol));
        return new SetupEnvelope(
            Protocol,
            Convert.ToBase64String(serverKey.ExportSubjectPublicKeyInfo()),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(nonce),
            Convert.ToBase64String(tag),
            Convert.ToBase64String(ciphertext));
    }
    finally
    {
        CryptographicOperations.ZeroMemory(sharedSecret);
        CryptographicOperations.ZeroMemory(encryptionKey);
        CryptographicOperations.ZeroMemory(plaintext);
        CryptographicOperations.ZeroMemory(ciphertext);
    }
}

static bool SecretsAvailable(string directory) =>
    File.Exists(Path.Combine(directory, "groq.key"))
    && File.Exists(Path.Combine(directory, "openrouter.key"));

static bool IsSafeReleaseName(string name) =>
    name.Length is > 0 and <= 180
    && name == Path.GetFileName(name)
    && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')
    && (name.Equals("RELEASES", StringComparison.Ordinal)
        || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase));

static string ContentType(string name) => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
    ? "application/json"
    : "application/octet-stream";

static string NormalizeCode(string code) => new(code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

static string ReadSecret(string prompt)
{
    Console.Error.Write(prompt);
    var characters = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.Error.WriteLine();
            return new string(characters.ToArray());
        }
        if (key.Key == ConsoleKey.Backspace && characters.Count > 0)
        {
            characters.RemoveAt(characters.Count - 1);
        }
        else if (!char.IsControl(key.KeyChar))
        {
            characters.Add(key.KeyChar);
        }
    }
}

static void SecureDirectory(string directory)
{
    Directory.CreateDirectory(directory);
    if (!OperatingSystem.IsWindows())
    {
        File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}

static void WriteSecret(string path, string secret)
{
    if (secret.Length < 10)
    {
        throw new InvalidDataException("The key appears to be too short.");
    }
    File.WriteAllText(path, secret.Trim(), new UTF8Encoding(false));
    if (!OperatingSystem.IsWindows())
    {
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}

static void PromoteRelease(string dataDirectory, string version)
{
    if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+$"))
    {
        throw new InvalidDataException("Release version is invalid.");
    }

    var incoming = Path.Combine(dataDirectory, "incoming", version);
    var destination = Path.Combine(dataDirectory, "releases");
    var setupName = "Stackwill.LesJoyeuxDictate-win-Setup.exe";
    if (Directory.Exists(destination)
        && Directory.EnumerateFiles(destination, $"*-{version}-full.nupkg").Any())
    {
        throw new InvalidOperationException($"Release {version} is already published and cannot be overwritten.");
    }
    var required = new[] { setupName, "releases.win.json", "assets.win.json", "RELEASES" };
    foreach (var name in required)
    {
        var path = Path.Combine(incoming, name);
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
        {
            throw new InvalidDataException($"Release is missing {name}.");
        }
    }
    if (new FileInfo(Path.Combine(incoming, setupName)).Length < 1024 * 1024)
    {
        throw new InvalidDataException("Setup executable is unexpectedly small.");
    }
    using (JsonDocument.Parse(File.ReadAllText(Path.Combine(incoming, "releases.win.json")))) { }
    if (!Directory.EnumerateFiles(incoming, $"*-{version}-full.nupkg").Any())
    {
        throw new InvalidDataException("Release is missing its full update package.");
    }

    Directory.CreateDirectory(destination);
    var files = Directory.EnumerateFiles(incoming)
        .Where(path => IsPromotableReleaseName(Path.GetFileName(path)))
        .OrderBy(path => IsFeedFile(Path.GetFileName(path)) ? 1 : 0)
        .ToArray();
    foreach (var source in files)
    {
        var name = Path.GetFileName(source);
        var temporary = Path.Combine(destination, name + ".new");
        File.Copy(source, temporary, true);
        File.Move(temporary, Path.Combine(destination, name), true);
    }
}

static bool IsPromotableReleaseName(string name) =>
    name.Length is > 0 and <= 180
    && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')
    && (name.Equals("RELEASES", StringComparison.Ordinal)
        || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase));

static bool IsFeedFile(string name) =>
    name.Equals("RELEASES", StringComparison.Ordinal) || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

sealed class EnrollmentStore(string directory)
{
    private readonly string statePath = Path.Combine(directory, "enrollments.json");
    private readonly string lockPath = Path.Combine(directory, "enrollments.lock");

    public string CreateCode(TimeSpan lifetime)
    {
        var raw = RandomNumberGenerator.GetBytes(16);
        var compact = Base32(raw);
        var code = string.Join('-', Enumerable.Range(0, (compact.Length + 3) / 4)
            .Select(index => compact.Substring(index * 4, Math.Min(4, compact.Length - index * 4))));
        WithState(state =>
        {
            state.Enrollments.RemoveAll(item => item.ExpiresUtc < DateTimeOffset.UtcNow.AddDays(-30));
            state.Enrollments.Add(new EnrollmentRecord(Hash(code), DateTimeOffset.UtcNow.Add(lifetime), null, null, null));
            return true;
        });
        return code;
    }

    public int CountAvailable() => WithState(state =>
        state.Enrollments.Count(item => item.ExpiresUtc > DateTimeOffset.UtcNow && item.RedeemedUtc is null));

    public SetupEnvelope? Redeem(string code, string deviceKeyHash, Func<SetupEnvelope> createEnvelope) =>
        WithState(state =>
        {
            var record = state.Enrollments.SingleOrDefault(item => item.CodeHash == Hash(code));
            if (record is null || record.ExpiresUtc <= DateTimeOffset.UtcNow)
            {
                return null;
            }
            if (record.RedeemedUtc is not null)
            {
                return record.DeviceKeyHash == deviceKeyHash ? record.Envelope : null;
            }

            var envelope = createEnvelope();
            var index = state.Enrollments.IndexOf(record);
            state.Enrollments[index] = record with
            {
                RedeemedUtc = DateTimeOffset.UtcNow,
                DeviceKeyHash = deviceKeyHash,
                Envelope = envelope,
            };
            return envelope;
        });

    private T WithState<T>(Func<EnrollmentState, T> operation)
    {
        Directory.CreateDirectory(directory);
        FileStream? fileLock = null;
        for (var attempt = 0; attempt < 50 && fileLock is null; attempt++)
        {
            try
            {
                fileLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                Thread.Sleep(100);
            }
        }
        using var heldLock = fileLock ?? throw new IOException("Enrollment store is busy.");
        var state = File.Exists(statePath)
            ? JsonSerializer.Deserialize<EnrollmentState>(File.ReadAllText(statePath)) ?? new()
            : new EnrollmentState();
        var result = operation(state);
        var temporary = statePath + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(state), new UTF8Encoding(false));
        File.Move(temporary, statePath, true);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(statePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.SetUnixFileMode(lockPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        return result;
    }

    private static string Hash(string code)
    {
        var normalized = new string(code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    private static string Base32(byte[] bytes)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var output = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                output.Append(alphabet[(buffer >> bits) & 31]);
            }
        }
        if (bits > 0)
        {
            output.Append(alphabet[(buffer << (5 - bits)) & 31]);
        }
        return output.ToString();
    }
}

sealed class EnrollmentState
{
    public List<EnrollmentRecord> Enrollments { get; init; } = [];
}

sealed record EnrollmentRecord(
    string CodeHash,
    DateTimeOffset ExpiresUtc,
    DateTimeOffset? RedeemedUtc,
    string? DeviceKeyHash,
    SetupEnvelope? Envelope);

sealed record SetupRequest(string Code, string DevicePublicKey);
sealed record SetupEnvelope(string Protocol, string ServerPublicKey, string Salt, string Nonce, string Tag, string Ciphertext);
sealed record CredentialPayload(string GroqApiKey, string OpenRouterApiKey);
