using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace EasyDictate.App;

public sealed record FriendlyError(string Heading, string Message)
{
    public static FriendlyError Describe(Exception exception)
    {
        var message = AllMessages(exception);
        if (exception is TaskCanceledException)
        {
            return new("The service took too long",
                "Check the internet connection and try once more. Any completed recording has been kept safely.");
        }
        if (exception is HttpRequestException)
        {
            return new("The internet service could not be reached",
                "Check that this computer is online, then try again. Any completed recording has been kept safely.");
        }
        if (message.Contains("No microphone sound", StringComparison.OrdinalIgnoreCase))
        {
            return new("No speech was recorded",
                "Check that the microphone is connected and not muted, then try again and speak for a few seconds.");
        }
        if (message.Contains("WaveIn", StringComparison.OrdinalIgnoreCase)
            || message.Contains("recording device", StringComparison.OrdinalIgnoreCase)
            || message.Contains("microphone", StringComparison.OrdinalIgnoreCase))
        {
            return new("The microphone could not be started",
                "Close any app using the microphone, check Windows microphone permission, then try again.");
        }
        if (message.Contains("clipboard", StringComparison.OrdinalIgnoreCase))
        {
            return new("Windows could not copy the text",
                "The completed text is still visible under Most recent text. Select it there and copy it manually.");
        }
        if (message.Contains("401", StringComparison.OrdinalIgnoreCase)
            || message.Contains("403", StringComparison.OrdinalIgnoreCase)
            || message.Contains("API key", StringComparison.OrdinalIgnoreCase)
            || message.Contains("authentication", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unauthorized", StringComparison.OrdinalIgnoreCase))
        {
            return new("The setup details need refreshing",
                "Open Settings and complete setup again with a new four-word code.");
        }
        if (message.Contains("429", StringComparison.OrdinalIgnoreCase)
            || message.Contains("rate limit", StringComparison.OrdinalIgnoreCase)
            || message.Contains("too many", StringComparison.OrdinalIgnoreCase))
        {
            return new("The service is busy",
                "Wait one minute and try again. Any completed recording has been kept safely.");
        }
        if (exception is InvalidDataException)
        {
            return new("The setup code could not be used",
                "Check all four words. If the code was already used or is over one hour old, ask for a new code and try again.");
        }
        if (exception is UnauthorizedAccessException)
        {
            return new("Windows blocked access",
                "Close the app, reopen it normally, and try again. If this repeats, copy the error details for help.");
        }
        if (exception is Win32Exception)
        {
            return new("Windows could not complete that step",
                "Try once more. If this repeats, copy the error details for help.");
        }
        if (exception is JsonException)
        {
            return new("A service returned an unreadable response",
                "Try once more. If this repeats, copy the error details for help.");
        }
        if (exception is IOException)
        {
            return new("Windows could not save a required file",
                "Check that the computer has free disk space, then try again. If this repeats, copy the error details.");
        }

        return new("Something unexpected happened",
            "Try once more. If it happens again, copy the error details and send them to the person helping you.");
    }

    private static string AllMessages(Exception exception)
    {
        var messages = new List<string>();
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }
        return string.Join(" ", messages);
    }
}
