using EasyDictate.Core;
using System.Security.Cryptography;

namespace EasyDictate.App;

public sealed record ClientErrorReport(
    string Reference,
    string Heading,
    string Message,
    string SafeDetails);

public static class ClientError
{
    public static ClientErrorReport Capture(AppPaths paths, string operation, Exception exception)
    {
        var reference = $"LJD-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{RandomNumberGenerator.GetHexString(2)}";
        var friendly = FriendlyError.Describe(exception);
        AppLog.Error(paths, reference, operation, exception);

        var details = string.Join(Environment.NewLine,
        [
            $"Reference: {reference}",
            $"Time (UTC): {DateTimeOffset.UtcNow:O}",
            $"App version: {typeof(ClientError).Assembly.GetName().Version}",
            $"Windows: {Environment.OSVersion}",
            $"Operation: {operation}",
            $"What happened: {friendly.Heading}",
            $"What to do: {friendly.Message}",
            $"Technical type: {exception.GetType().FullName}",
            $"Technical message: {AppLog.Sanitize(exception.Message)}",
            $"Log file: {paths.LogFile}",
            "Provider keys, setup codes and dictated text are not included in these details.",
        ]);
        return new(reference, friendly.Heading, friendly.Message, details);
    }
}
