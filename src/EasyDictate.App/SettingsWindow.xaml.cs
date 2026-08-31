using EasyDictate.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace EasyDictate.App;

public partial class SettingsWindow : Window
{
    private readonly AppPaths paths;
    private readonly CredentialStore credentials;
    private string? lastErrorDetails;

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
        try
        {
            SaveManualCredentialsTransactionally();

            UpdatedSettings = UpdatedSettings with
            {
                CustomSystemPrompt = CustomSystemPromptBox.Text.Trim(),
                PolishGrammar = PolishCheckBox.IsChecked == true,
                PasteAutomatically = AutoPasteCheckBox.IsChecked == true,
                VerboseDebugLogging = VerboseLoggingCheckBox.IsChecked == true,
            };
            UpdatedSettings.Save(paths.SettingsFile);
            AppLog.Info(paths, "Settings saved successfully.");
            DialogResult = true;
        }
        catch (Exception exception)
        {
            ShowSettingsError("Saving settings", exception);
        }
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
        CopySetupErrorButton.Visibility = Visibility.Collapsed;
        AppLog.Info(paths, "Four-word setup started.");
        try
        {
            var secrets = await EnrollmentClient.RedeemAsync(SetupCodeBox.Text);
            SaveProviderCredentials(secrets);
            SetupCodeBox.Clear();
            ImportStatusText.Foreground = (System.Windows.Media.Brush)FindResource("GovGreen");
            ImportStatusText.Text = "Setup complete. You are ready to dictate.";
            AppLog.Info(paths, "Four-word setup completed and credentials were saved.");
            GroqKeyBox.Clear();
            OpenRouterKeyBox.Clear();
        }
        catch (Exception exception)
        {
            ShowSettingsError("Completing initial setup", exception);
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

    private void SaveManualCredentialsTransactionally()
    {
        var newGroq = GroqKeyBox.Password.Trim();
        var newOpenRouter = OpenRouterKeyBox.Password.Trim();
        if (newGroq.Length == 0 && newOpenRouter.Length == 0)
        {
            return;
        }

        var previousGroq = credentials.Read(CredentialStore.GroqTarget);
        var previousOpenRouter = credentials.Read(CredentialStore.OpenRouterTarget);
        try
        {
            if (newGroq.Length > 0)
            {
                credentials.Write(CredentialStore.GroqTarget, newGroq);
            }
            if (newOpenRouter.Length > 0)
            {
                credentials.Write(CredentialStore.OpenRouterTarget, newOpenRouter);
            }

            GroqKeyBox.Clear();
            OpenRouterKeyBox.Clear();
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
        try
        {
            paths.EnsureCreated();
            Process.Start(new ProcessStartInfo { FileName = paths.RootDirectory, UseShellExecute = true });
        }
        catch (Exception exception)
        {
            ShowSettingsError("Opening the log folder", exception);
        }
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

    private void ShowSettingsError(string operation, Exception exception)
    {
        var report = ClientError.Capture(paths, operation, exception);
        lastErrorDetails = report.SafeDetails;
        ImportStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(212, 53, 28));
        ImportStatusText.Text = $"{report.Heading}. {report.Message} Reference: {report.Reference}";
        CopySetupErrorButton.Content = "Copy error details";
        CopySetupErrorButton.Visibility = Visibility.Visible;
        RefreshLog();
    }

    private void CopySetupError_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(lastErrorDetails))
        {
            return;
        }

        try
        {
            Clipboard.SetText(lastErrorDetails);
            CopySetupErrorButton.Content = "Details copied";
        }
        catch (Exception exception)
        {
            var report = ClientError.Capture(paths, "Copying setup error details", exception);
            ImportStatusText.Text = $"Windows could not copy the details. Use Open log folder below. Reference: {report.Reference}";
        }
    }
}
