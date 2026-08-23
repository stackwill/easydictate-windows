using EasyDictate.Core;
using System.Net;
using System.Text;
using System.Text.Json;

var failures = new List<string>();

Check("accuracy model is the default", new AppSettings().GroqModel == "whisper-large-v3");
Check("grammar model is stable Flash", new AppSettings().GrammarModel == "google/gemini-2.5-flash");
Check("automatic paste is enabled by default", new AppSettings().PasteAutomatically);
Check("prompt forbids rewriting", GrammarPrompt.SystemInstruction.Contains("do not rewrite", StringComparison.OrdinalIgnoreCase)
    || GrammarPrompt.SystemInstruction.Contains("Preserve the author's wording", StringComparison.Ordinal));
var delimitedMessage = GrammarPrompt.BuildUserMessage("Chapter one.");
Check("user content is delimited",
    delimitedMessage.Contains("<manuscript>", StringComparison.Ordinal)
    && delimitedMessage.Contains("Chapter one.", StringComparison.Ordinal)
    && delimitedMessage.Contains("</manuscript>", StringComparison.Ordinal));
var customSystemInstruction = GrammarPrompt.BuildSystemInstruction("Replace joyful with joyous.");
Check("custom system prompt is appended as user input",
    customSystemInstruction.Contains("<user_custom_instructions>", StringComparison.Ordinal)
    && customSystemInstruction.Contains("Replace joyful with joyous.", StringComparison.Ordinal)
    && customSystemInstruction.Contains("</user_custom_instructions>", StringComparison.Ordinal));

var grammarHandler = new CapturingHandler("""{"choices":[{"message":{"content":"Corrected text."}}]}""");
var grammarResult = await new GrammarClient(new HttpClient(grammarHandler)).PolishAsync(
    "raw text", "openrouter-secret", "google/gemini-2.5-flash", "Use Les Joyeux.");
Check("grammar response is parsed", grammarResult == "Corrected text.");
Check("OpenRouter bearer token is sent", grammarHandler.Authorization == "Bearer openrouter-secret");
Check("OpenRouter model is sent", grammarHandler.Body.Contains("google/gemini-2.5-flash", StringComparison.Ordinal));
Check("conservative prompt is sent", grammarHandler.Body.Contains("Preserve the author", StringComparison.Ordinal));
Check("custom system prompt is sent", grammarHandler.Body.Contains("Use Les Joyeux.", StringComparison.Ordinal));

var audioFile = Path.Combine(Path.GetTempPath(), "easydictate-audio-" + Guid.NewGuid().ToString("N") + ".wav");
await File.WriteAllBytesAsync(audioFile, [82, 73, 70, 70]);
try
{
    var transcriptionHandler = new CapturingHandler("""{"text":"A faithful transcript."}""");
    var transcriptionResult = await new TranscriptionClient(new HttpClient(transcriptionHandler)).TranscribeAsync(
        audioFile,
        "groq-secret",
        new AppSettings());
    Check("transcription response is parsed", transcriptionResult == "A faithful transcript.");
    Check("Groq bearer token is sent", transcriptionHandler.Authorization == "Bearer groq-secret");
    Check("accuracy model is posted", transcriptionHandler.Body.Contains("whisper-large-v3", StringComparison.Ordinal));
}
finally
{
    File.Delete(audioFile);
}

var temporary = Path.Combine(Path.GetTempPath(), "easydictate-core-test-" + Guid.NewGuid().ToString("N"));
try
{
    var settingsPath = Path.Combine(temporary, "settings.json");
    var expected = new AppSettings
    {
        CustomSystemPrompt = "Use Aldous and Wetherby.",
        HistoryLimit = 12,
        PasteAutomatically = false,
        VerboseDebugLogging = true,
    };
    expected.Save(settingsPath);
    var actual = AppSettings.Load(settingsPath);
    Check("settings round trip",
        actual.CustomSystemPrompt == expected.CustomSystemPrompt
        && actual.HistoryLimit == 12
        && !actual.PasteAutomatically
        && actual.VerboseDebugLogging);

    await File.WriteAllTextAsync(settingsPath, """{"VocabularyHint":"Aldous, Wetherby"}""");
    var migrated = AppSettings.Load(settingsPath);
    Check("legacy vocabulary migrates to custom prompt", migrated.CustomSystemPrompt == "Aldous, Wetherby");

    var bundlePath = Path.Combine(temporary, "setup" + ApiKeyBundle.RandomExtension());
    var bundleSecrets = new ApiKeyBundleSecrets("groq-secret-value", "openrouter-secret-value");
    ApiKeyBundle.Create(bundlePath, bundleSecrets, "482951-secure");
    Check("key bundle is detected regardless of extension", ApiKeyBundle.IsBundle(bundlePath));
    Check("key bundle extension is random-looking", Path.GetExtension(bundlePath).Length == 11);
    var bundleText = await File.ReadAllTextAsync(bundlePath);
    Check("key bundle contains no plaintext keys",
        !bundleText.Contains(bundleSecrets.GroqApiKey, StringComparison.Ordinal)
        && !bundleText.Contains(bundleSecrets.OpenRouterApiKey, StringComparison.Ordinal));
    var decryptedSecrets = ApiKeyBundle.Decrypt(bundlePath, "482951-secure");
    Check("key bundle decrypts with the PIN", decryptedSecrets == bundleSecrets);

    var wrongPinRejected = false;
    try
    {
        _ = ApiKeyBundle.Decrypt(bundlePath, "wrong-pin");
    }
    catch (InvalidDataException)
    {
        wrongPinRejected = true;
    }
    Check("wrong bundle PIN is rejected", wrongPinRejected);

    var tampered = bundleText.Replace("ciphertext\"", "ciphertext\":\"AA\",\"ignored\"", StringComparison.Ordinal);
    await File.WriteAllTextAsync(bundlePath, tampered);
    var tamperingRejected = false;
    try
    {
        _ = ApiKeyBundle.Decrypt(bundlePath, "482951-secure");
    }
    catch (Exception exception) when (exception is InvalidDataException or JsonException)
    {
        tamperingRejected = true;
    }
    Check("tampered key bundle is rejected", tamperingRejected);
}
finally
{
    if (Directory.Exists(temporary))
    {
        Directory.Delete(temporary, true);
    }
}

if (failures.Count > 0)
{
    Console.Error.WriteLine(string.Join(Environment.NewLine, failures));
    return 1;
}

Console.WriteLine("All EasyDictate.Core checks passed.");
return 0;

void Check(string name, bool condition)
{
    if (!condition)
    {
        failures.Add("FAILED: " + name);
    }
}

sealed class CapturingHandler(string responseBody) : HttpMessageHandler
{
    public string Body { get; private set; } = string.Empty;
    public string Authorization { get; private set; } = string.Empty;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Authorization = request.Headers.Authorization?.ToString() ?? string.Empty;
        Body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
        };
    }
}
