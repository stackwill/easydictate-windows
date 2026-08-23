using EasyDictate.Core;

if (args.Length > 1 || args is [string command] && command is "--help" or "-h")
{
    Console.WriteLine("Usage: dotnet run --project tools/LesJoyeuxDictate.KeyBundle -- [output-directory]");
    return args.Length > 1 ? 1 : 0;
}

var outputDirectory = args.Length == 1 ? Path.GetFullPath(args[0]) : Environment.CurrentDirectory;
Directory.CreateDirectory(outputDirectory);

Console.WriteLine("Create an encrypted Les Joyeux Dictate setup file.");
Console.WriteLine("Nothing entered here is sent anywhere or written to command history.");

var groqKey = ReadHidden("Groq API key: ");
var openRouterKey = ReadHidden("OpenRouter API key: ");
var pin = ReadHidden("PIN or passphrase (at least 6 characters): ");
var confirmation = ReadHidden("Enter the PIN again: ");

if (pin != confirmation)
{
    Console.Error.WriteLine("The PINs did not match. No file was created.");
    return 1;
}

var outputPath = Path.Combine(outputDirectory, "les-joyeux-setup" + ApiKeyBundle.RandomExtension());
try
{
    ApiKeyBundle.Create(outputPath, new ApiKeyBundleSecrets(groqKey, openRouterKey), pin);
    Console.WriteLine($"Encrypted setup file created: {outputPath}");
    Console.WriteLine("Send the file and PIN separately. Do not rename it to reveal what it contains.");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static string ReadHidden(string prompt)
{
    Console.Write(prompt);
    var value = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return new string(value.ToArray());
        }

        if (key.Key == ConsoleKey.Backspace && value.Count > 0)
        {
            value.RemoveAt(value.Count - 1);
            Console.Write("\b \b");
        }
        else if (!char.IsControl(key.KeyChar))
        {
            value.Add(key.KeyChar);
            Console.Write('*');
        }
    }
}
