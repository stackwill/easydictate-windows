using EasyDictate.Core;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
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

    private async void CompleteSetup_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SetupCodeBox.Text))
        {
            ImportStatusText.Foreground = (System.Windows.Media.Brush)FindResource("GovDarkGrey");
            ImportStatusText.Text = "Enter your setup code first.";
            return;
        }

        CompleteSetupButton.IsEnabled = false;
        SetupCodeBox.IsEnabled = false;
        ImportStatusText.Foreground = (System.Windows.Media.Brush)FindResource("GovDarkGrey");
        ImportStatusText.Text = "Completing setup…";
        try
        {
            var secrets = await EnrollmentClient.RedeemAsync(SetupCodeBox.Text);
            SaveProviderCredentials(secrets);
            SetupCodeBox.Clear();
            ImportStatusText.Foreground = (System.Windows.Media.Brush)FindResource("GovGreen");
            ImportStatusText.Text = "Setup complete. You are ready to dictate.";
            GroqKeyBox.Clear();
            OpenRouterKeyBox.Clear();
        }
        catch (Exception exception) when (exception is InvalidDataException or HttpRequestException or TaskCanceledException or Win32Exception)
        {
            ImportStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(212, 53, 28));
            ImportStatusText.Text = exception switch
            {
                TaskCanceledException => "The setup service did not respond. Check the internet connection and try again.",
                Win32Exception => "Windows could not save the setup details. Try again or ask for help.",
                _ => exception.Message,
            };
        }
        finally
        {
            CompleteSetupButton.IsEnabled = true;
            SetupCodeBox.IsEnabled = true;
        }
    }

    private void SaveProviderCredentials(ProviderCredentials secrets)
    {
        var previousGroq = credentials.Read(CredentialStore.GroqTarget);
        var previousOpenRouter = credentials.Read(CredentialStore.OpenRouterTarget);
        try
        {
            credentials.Write(CredentialStore.GroqTarget, secrets.GroqApiKey);
            credentials.Write(CredentialStore.OpenRouterTarget, secrets.OpenRouterApiKey);
        }
        catch
        {
            RestoreCredential(CredentialStore.GroqTarget, previousGroq);
            RestoreCredential(CredentialStore.OpenRouterTarget, previousOpenRouter);
            throw;
        }
    }

    private void RestoreCredential(string target, string? previousValue)
    {
        if (previousValue is null)
        {
            credentials.Delete(target);
        }
        else
        {
            credentials.Write(target, previousValue);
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
