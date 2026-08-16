namespace EasyDictate.Core;

public sealed record AppPaths(string RootDirectory)
{
    public string SettingsFile => Path.Combine(RootDirectory, "settings.json");
    public string HistoryDirectory => Path.Combine(RootDirectory, "History");
    public string LogFile => Path.Combine(RootDirectory, "easydictate.log");

    public static AppPaths ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDictate"));

    public void EnsureCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(HistoryDirectory);
    }
}
