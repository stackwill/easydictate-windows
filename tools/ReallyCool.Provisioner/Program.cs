using System.Diagnostics;
using EasyDictate.App;

var verify = args.Contains("--verify", StringComparer.OrdinalIgnoreCase);
var positional = args.Where(value => !value.Equals("--verify", StringComparison.OrdinalIgnoreCase)).ToArray();
var server = positional.Length == 1 ? positional[0] : "will@192.168.1.35";
if (positional.Length > 1)
{
    Console.Error.WriteLine("Usage: ReallyCool.Provisioner [--verify] [user@server]");
    return 2;
}

var store = new CredentialStore();
var groq = store.Read(CredentialStore.GroqTarget);
var openRouter = store.Read(CredentialStore.OpenRouterTarget);
if (string.IsNullOrWhiteSpace(groq) || string.IsNullOrWhiteSpace(openRouter))
{
    Console.Error.WriteLine("Both provider keys must already be saved in Les Joyeux Dictate on this Windows account.");
    return 1;
}

if (verify)
{
    var code = await RunSshAsync(server,
        "REALLYCOOL_DATA_DIR=$HOME/.local/share/reallycool-backend/data $HOME/.local/share/reallycool-backend/app/reallycool-backend create-code 1");
    var received = await EnrollmentClient.RedeemAsync(code.Trim());
    if (!FixedTimeEqual(groq, received.GroqApiKey) || !FixedTimeEqual(openRouter, received.OpenRouterApiKey))
    {
        Console.Error.WriteLine("Enrollment returned credentials that do not match this administrator account.");
        return 1;
    }
    Console.WriteLine("Live setup-code enrollment succeeded and returned the expected credentials.");
    return 0;
}

var output = await RunSshAsync(server,
    "REALLYCOOL_DATA_DIR=$HOME/.local/share/reallycool-backend/data $HOME/.local/share/reallycool-backend/app/reallycool-backend configure-stdin",
    groq,
    openRouter);
groq = null;
openRouter = null;
Console.WriteLine(output.Trim());
return 0;

static async Task<string> RunSshAsync(string server, string command, params string[] inputLines)
{
    var startInfo = new ProcessStartInfo
    {
    FileName = "ssh",
    UseShellExecute = false,
    RedirectStandardInput = true,
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    };
    startInfo.ArgumentList.Add(server);
    startInfo.ArgumentList.Add(command);

    using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start SSH.");
    foreach (var line in inputLines)
    {
        await process.StandardInput.WriteLineAsync(line);
    }
    process.StandardInput.Close();

    var output = await process.StandardOutput.ReadToEndAsync();
    var error = await process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Remote command failed." : error.Trim());
    }
    return output;
}

static bool FixedTimeEqual(string first, string second)
{
    var firstBytes = System.Text.Encoding.UTF8.GetBytes(first);
    var secondBytes = System.Text.Encoding.UTF8.GetBytes(second);
    try
    {
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(firstBytes, secondBytes);
    }
    finally
    {
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(firstBytes);
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(secondBytes);
    }
}
