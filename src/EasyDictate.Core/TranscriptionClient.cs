using System.Net.Http.Headers;
using System.Text.Json;

namespace EasyDictate.Core;

public sealed class TranscriptionClient(HttpClient httpClient)
{
    public async Task<string> TranscribeAsync(
        string audioPath,
        string apiKey,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        await using var audio = File.OpenRead(audioPath);
        using var audioContent = new StreamContent(audio);
        audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(audioContent, "file", Path.GetFileName(audioPath));
        form.Add(new StringContent(settings.GroqModel), "model");
        form.Add(new StringContent(settings.Language), "language");
        form.Add(new StringContent("0"), "temperature");
        if (!string.IsNullOrWhiteSpace(settings.VocabularyHint))
        {
            form.Add(new StringContent(settings.VocabularyHint), "prompt");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/audio/transcriptions")
        {
            Content = form,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.UserAgent.ParseAdd("EasyDictate-Windows/0.1");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(ApiError("Groq transcription failed", body, response.StatusCode));
        }

        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("text", out var textElement))
        {
            throw new InvalidOperationException("Groq returned a response without transcript text.");
        }

        var text = textElement.GetString()?.Trim();
        return !string.IsNullOrEmpty(text)
            ? text
            : throw new InvalidOperationException("Groq returned an empty transcript.");
    }

    private static string ApiError(string prefix, string body, System.Net.HttpStatusCode status)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("message", out var message))
            {
                return $"{prefix}: {message.GetString()}";
            }
        }
        catch (JsonException)
        {
        }

        return $"{prefix} ({(int)status}).";
    }
}
