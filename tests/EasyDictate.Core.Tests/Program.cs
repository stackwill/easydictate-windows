using EasyDictate.Core;
using System.Net;
using System.Text;

var failures = new List<string>();

Check("accuracy model is the default", new AppSettings().GroqModel == "whisper-large-v3");
Check("grammar model is stable Flash", new AppSettings().GrammarModel == "google/gemini-2.5-flash");
Check("prompt forbids rewriting", GrammarPrompt.SystemInstruction.Contains("do not rewrite", StringComparison.OrdinalIgnoreCase)
    || GrammarPrompt.SystemInstruction.Contains("Preserve the author's wording", StringComparison.Ordinal));
var delimitedMessage = GrammarPrompt.BuildUserMessage("Chapter one.");
Check("user content is delimited",
    delimitedMessage.Contains("<manuscript>", StringComparison.Ordinal)
    && delimitedMessage.Contains("Chapter one.", StringComparison.Ordinal)
    && delimitedMessage.Contains("</manuscript>", StringComparison.Ordinal));

var grammarHandler = new CapturingHandler("""{"choices":[{"message":{"content":"Corrected text."}}]}""");
var grammarResult = await new GrammarClient(new HttpClient(grammarHandler)).PolishAsync(
    "raw text", "openrouter-secret", "google/gemini-2.5-flash");
Check("grammar response is parsed", grammarResult == "Corrected text.");
Check("OpenRouter bearer token is sent", grammarHandler.Authorization == "Bearer openrouter-secret");
Check("OpenRouter model is sent", grammarHandler.Body.Contains("google/gemini-2.5-flash", StringComparison.Ordinal));
Check("conservative prompt is sent", grammarHandler.Body.Contains("Preserve the author", StringComparison.Ordinal));

var audioFile = Path.Combine(Path.GetTempPath(), "easydictate-audio-" + Guid.NewGuid().ToString("N") + ".wav");
await File.WriteAllBytesAsync(audioFile, [82, 73, 70, 70]);
try
{
    var transcriptionHandler = new CapturingHandler("""{"text":"A faithful transcript."}""");
    var transcriptionResult = await new TranscriptionClient(new HttpClient(transcriptionHandler)).TranscribeAsync(
        audioFile,
        "groq-secret",
        new AppSettings { VocabularyHint = "Wetherby" });
    Check("transcription response is parsed", transcriptionResult == "A faithful transcript.");
    Check("Groq bearer token is sent", transcriptionHandler.Authorization == "Bearer groq-secret");
    Check("accuracy model is posted", transcriptionHandler.Body.Contains("whisper-large-v3", StringComparison.Ordinal));
    Check("vocabulary hint is posted", transcriptionHandler.Body.Contains("Wetherby", StringComparison.Ordinal));
}
finally
{
    File.Delete(audioFile);
}

var temporary = Path.Combine(Path.GetTempPath(), "easydictate-core-test-" + Guid.NewGuid().ToString("N"));
try
{
    var settingsPath = Path.Combine(temporary, "settings.json");
    var expected = new AppSettings { VocabularyHint = "Aldous, Wetherby", HistoryLimit = 12 };
    expected.Save(settingsPath);
    var actual = AppSettings.Load(settingsPath);
    Check("settings round trip", actual.VocabularyHint == expected.VocabularyHint && actual.HistoryLimit == 12);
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
