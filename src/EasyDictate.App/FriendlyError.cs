using System.Net;
using System.Net.Http;

namespace EasyDictate.App;

public static class FriendlyError
{
    public static string Message(Exception exception) => exception switch
    {
        HttpRequestException => "The internet service could not be reached. The recording has been kept safely so it can be recovered.",
        TaskCanceledException => "The request took too long. The recording has been kept safely.",
        UnauthorizedAccessException => "Windows blocked access to a required file. Check the debug log in Settings for details.",
        _ when exception.Message.Contains("401", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("API key", StringComparison.OrdinalIgnoreCase)
            => "The connection details need attention. Open Settings and complete setup again.",
        _ => exception.Message,
    };
}
