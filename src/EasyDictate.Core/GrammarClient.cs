using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace EasyDictate.Core;

public sealed class GrammarClient(HttpClient httpClient)
{
    public async Task<string> PolishAsync(
        string rawTranscript,
        string apiKey,
        string model,
        string customSystemPrompt,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            model,
            temperature = 0.1,
            messages = new object[]
            {
                new { role = "system", content = GrammarPrompt.BuildSystemInstruction(customSystemPrompt) },
                new { role = "user", content = GrammarPrompt.BuildUserMessage(rawTranscript) },
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add("HTTP-Referer", "https://github.com/easydictate/easydictate");
        request.Headers.Add("X-Title", "Les Joyeux Dictate");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(ParseError(body, response.StatusCode));
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        if (!root.TryGetProperty("choices", out var choices)
            || choices.GetArrayLength() == 0
            || !choices[0].TryGetProperty("message", out var message)
            || !message.TryGetProperty("content", out var content))
        {
            throw new InvalidOperationException("OpenRouter returned a response without corrected text.");
        }

        var corrected = content.GetString()?.Trim();
        return !string.IsNullOrEmpty(corrected)
            ? corrected
            : throw new InvalidOperationException("OpenRouter returned empty corrected text.");
    }

    private static string ParseError(string body, System.Net.HttpStatusCode status)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("message", out var message))
            {
                return $"Grammar correction failed: {message.GetString()}";
            }
        }
        catch (JsonException)
        {
        }

        return $"Grammar correction failed ({(int)status}). The raw transcript is safe in History.";
    }
}
