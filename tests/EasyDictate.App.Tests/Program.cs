using EasyDictate.App;
using EasyDictate.Core;
using System.ComponentModel;
using System.Text.Json;

var failures = new List<string>();
var temporary = Path.Combine(Path.GetTempPath(), "easydictate-app-tests-" + Guid.NewGuid().ToString("N"));
var paths = new AppPaths(temporary);
try
{
    Check("network failures explain connectivity", FriendlyError.Describe(new HttpRequestException()).Heading.Contains("internet", StringComparison.OrdinalIgnoreCase));
    Check("timeouts explain delay", FriendlyError.Describe(new TaskCanceledException()).Heading.Contains("too long", StringComparison.OrdinalIgnoreCase));
    Check("authentication failures direct setup", FriendlyError.Describe(new InvalidOperationException("HTTP 401 API key invalid")).Message.Contains("setup", StringComparison.OrdinalIgnoreCase));
    Check("rate limits request a wait", FriendlyError.Describe(new InvalidOperationException("429 rate limit")).Message.Contains("Wait", StringComparison.OrdinalIgnoreCase));
    Check("bad setup codes explain expiry and reuse", FriendlyError.Describe(new InvalidDataException("code rejected")).Message.Contains("already used", StringComparison.OrdinalIgnoreCase));
    Check("silent microphone is distinguished", FriendlyError.Describe(new InvalidOperationException("No microphone sound was recorded.")).Heading.Contains("No speech", StringComparison.OrdinalIgnoreCase));
    Check("microphone startup is distinguished", FriendlyError.Describe(new InvalidOperationException("WaveIn device unavailable")).Heading.Contains("microphone", StringComparison.OrdinalIgnoreCase));
    Check("clipboard failure preserves visible text", FriendlyError.Describe(new InvalidOperationException("Windows could not access the clipboard.")).Message.Contains("Most recent text", StringComparison.OrdinalIgnoreCase));
    Check("disk errors mention space", FriendlyError.Describe(new IOException()).Message.Contains("disk space", StringComparison.OrdinalIgnoreCase));
    Check("bad service JSON is distinguished", FriendlyError.Describe(new JsonException()).Heading.Contains("unreadable", StringComparison.OrdinalIgnoreCase));
    Check("Windows errors give retry guidance", FriendlyError.Describe(new Win32Exception()).Message.Contains("Try", StringComparison.OrdinalIgnoreCase));

    const string groqShapedSecret = "gsk_should_never_appear_123456789";
    const string openRouterShapedSecret = "sk-or-v1-should_never_appear_123456789";
    const string bearerSecret = "Bearer should-never-appear";
    var report = ClientError.Capture(paths, "Stress-test diagnostics",
        new InvalidOperationException($"Failed with {groqShapedSecret} {openRouterShapedSecret} {bearerSecret}"));
    var log = await File.ReadAllTextAsync(paths.LogFile);
    Check("error reference is user-readable", report.Reference.StartsWith("LJD-", StringComparison.Ordinal));
    Check("safe details include operation", report.SafeDetails.Contains("Stress-test diagnostics", StringComparison.Ordinal));
    Check("safe details omit Groq-shaped secret", !report.SafeDetails.Contains(groqShapedSecret, StringComparison.Ordinal));
    Check("safe details omit OpenRouter-shaped secret", !report.SafeDetails.Contains(openRouterShapedSecret, StringComparison.Ordinal));
    Check("safe details omit bearer secret", !report.SafeDetails.Contains("should-never-appear", StringComparison.Ordinal));
    Check("log omits Groq-shaped secret", !log.Contains(groqShapedSecret, StringComparison.Ordinal));
    Check("log omits OpenRouter-shaped secret", !log.Contains(openRouterShapedSecret, StringComparison.Ordinal));
    Check("log omits bearer secret", !log.Contains("should-never-appear", StringComparison.Ordinal));

    paths.EnsureCreated();
    await File.WriteAllTextAsync(paths.SettingsFile, "{ definitely not valid json");
    var recovered = SafeSettingsLoader.Load(paths, out var warning);
    Check("corrupt settings recover to defaults", recovered == new AppSettings());
    Check("corrupt settings produce a visible warning", warning is not null);
    Check("corrupt settings are preserved for diagnosis", Directory.EnumerateFiles(temporary, "settings-unreadable-*.json").Any());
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

Console.WriteLine("All EasyDictate.App diagnostic checks passed.");
return 0;

void Check(string name, bool condition)
{
    if (!condition)
    {
        failures.Add("FAILED: " + name);
    }
}
