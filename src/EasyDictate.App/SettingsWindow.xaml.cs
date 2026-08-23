using EasyDictate.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace EasyDictate.App;

public partial class SettingsWindow : Window
{
    private readonly AppPaths paths;
    private readonly CredentialStore credentials;

    public SettingsWindow(AppPaths paths, CredentialStore credentials, AppSettings settings)
    {
        InitializeComponent();
        this.paths = paths;
        this.credentials = credentials;
        UpdatedSettings = settings;
        CustomSystemPromptBox.Text = settings.CustomSystemPrompt;
        PolishCheckBox.IsChecked = settings.PolishGrammar;
        AutoPasteCheckBox.IsChecked = settings.PasteAutomatically;
        VerboseLoggingCheckBox.IsChecked = settings.VerboseDebugLogging;
        RefreshLog();
    }

    public AppSettings UpdatedSettings { get; private set; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(GroqKeyBox.Password))
        {
            credentials.Write(CredentialStore.GroqTarget, GroqKeyBox.Password.Trim());
            GroqKeyBox.Clear();
        }

        if (!string.IsNullOrWhiteSpace(OpenRouterKeyBox.Password))
        {
            credentials.Write(CredentialStore.OpenRouterTarget, OpenRouterKeyBox.Password.Trim());
            OpenRouterKeyBox.Clear();
        }

        UpdatedSettings = UpdatedSettings with
        {
            CustomSystemPrompt = CustomSystemPromptBox.Text.Trim(),
            PolishGrammar = PolishCheckBox.IsChecked == true,
            PasteAutomatically = AutoPasteCheckBox.IsChecked == true,
            VerboseDebugLogging = VerboseLoggingCheckBox.IsChecked == true,
        };
        UpdatedSettings.Save(paths.SettingsFile);
        AppLog.Verbose(paths, UpdatedSettings, "Settings saved.");
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ImportSetupFile_Click(object sender, RoutedEventArgs e)
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose your Les Joyeux Dictate setup file",
            Filter = "Les Joyeux Dictate setup file|*.*",
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(downloads) ? downloads : null,
        };

        if (dialog.ShowDialog(this) == true && KeyBundleImportFlow.Show(this, dialog.FileName, credentials))
        {
            ImportStatusText.Text = "Setup complete. You are ready to dictate.";
            GroqKeyBox.Clear();
            OpenRouterKeyBox.Clear();
        }
    }

    private void RefreshLog_Click(object sender, RoutedEventArgs e) => RefreshLog();

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        paths.EnsureCreated();
        Process.Start(new ProcessStartInfo { FileName = paths.RootDirectory, UseShellExecute = true });
    }

    private void RefreshLog()
    {
        if (!File.Exists(paths.LogFile))
        {
            DebugLogBox.Text = "No log entries yet.";
            return;
        }

        using var stream = new FileStream(paths.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        DebugLogBox.Text = reader.ReadToEnd();
        DebugLogBox.ScrollToEnd();
    }
}
