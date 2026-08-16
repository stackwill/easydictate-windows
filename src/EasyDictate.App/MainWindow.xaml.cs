using EasyDictate.Core;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;

namespace EasyDictate.App;

public sealed record UserStatus(string Title, string Message);

public partial class MainWindow : Window
{
    private readonly AppPaths paths = AppPaths.ForCurrentUser();
    private readonly CredentialStore credentials = new();
    private readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(3) };
    private readonly WindowsAudioRecorder recorder = new();
    private readonly GlobalHotKey hotKey = new();
    private readonly ClipboardPaster paster = new();
    private readonly SemaphoreSlim sessionLock = new(1, 1);
    private AppSettings settings;
    private bool recording;

    public MainWindow()
    {
        InitializeComponent();
        paths.EnsureCreated();
        settings = AppSettings.Load(paths.SettingsFile);
        VocabularyBox.Text = settings.VocabularyHint;
        PolishCheckBox.IsChecked = settings.PolishGrammar;
        SetupExpander.IsExpanded = !HasRequiredSecrets;
        SourceInitialized += MainWindow_SourceInitialized;
        _ = new WindowInteropHelper(this).EnsureHandle();
        Closed += (_, _) => DisposeServices();
    }

    public event EventHandler<UserStatus>? StatusChanged;

    public bool HasRequiredSecrets =>
        !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.GroqTarget))
        && (!settings.PolishGrammar || !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.OpenRouterTarget)));

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        try
        {
            hotKey.Register(source, ToggleFromHotKeyAsync);
        }
        catch (Exception exception)
        {
            Log(exception);
            ShowStatus("Shortcut unavailable", "Ctrl+Alt+Space is already in use. The large recording button still works.");
        }
    }

    private async void ToggleFromHotKeyAsync()
    {
        await ToggleRecordingAsync(pasteWhenDone: true);
    }

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        // The main-window button is useful for testing and copies the result. The global shortcut
        // is the safe route for pasting because it leaves Word as the active application.
        await ToggleRecordingAsync(pasteWhenDone: false);
    }

    private async Task ToggleRecordingAsync(bool pasteWhenDone)
    {
        if (recording)
        {
            await FinishRecordingAsync(pasteWhenDone);
            return;
        }

        if (!HasRequiredSecrets)
        {
            SetupExpander.IsExpanded = true;
            ShowStatus("Setup needed", "Enter and save the Groq and OpenRouter API keys first.");
            Show();
            Activate();
            return;
        }

        if (!await sessionLock.WaitAsync(0))
        {
            ShowStatus("Please wait", "The previous dictation is still being processed.");
            return;
        }

        try
        {
            recorder.Start(new SessionStore(paths).NewAudioPath());
            recording = true;
            RecordButton.Content = "Stop and transcribe";
            ShowStatus("Recording", "Speak clearly. Press Ctrl+Alt+Space again when finished.");
            System.Media.SystemSounds.Asterisk.Play();
        }
        catch (Exception exception)
        {
            sessionLock.Release();
            ShowFailure(exception);
        }
    }

    private async Task FinishRecordingAsync(bool pasteWhenDone)
    {
        recording = false;
        RecordButton.IsEnabled = false;
        RecordButton.Content = "Working…";
        ShowStatus("Transcribing", "Your recording is safe. This may take a few seconds.");
        System.Media.SystemSounds.Beep.Play();

        string? audioPath = null;
        string raw = string.Empty;
        string? polished = null;
        string? grammarWarning = null;
        var id = SessionStore.NewId();
        try
        {
            audioPath = recorder.CurrentAudioPath;
            audioPath = await recorder.StopAsync();
            raw = await new TranscriptionClient(httpClient).TranscribeAsync(
                audioPath,
                credentials.Read(CredentialStore.GroqTarget)!,
                settings);

            polished = raw;
            if (settings.PolishGrammar)
            {
                try
                {
                    polished = await new GrammarClient(httpClient).PolishAsync(
                        raw,
                        credentials.Read(CredentialStore.OpenRouterTarget)!,
                        settings.GrammarModel);
                }
                catch (Exception grammarException)
                {
                    grammarWarning = grammarException.Message;
                    Log(grammarException);
                }
            }

            await new SessionStore(paths).SaveAsync(new DictationSession(
                id, DateTimeOffset.UtcNow, audioPath, raw, polished, grammarWarning));
            new SessionStore(paths).Trim(settings.HistoryLimit);

            TranscriptBox.Text = polished;
            paster.Copy(polished);
            if (pasteWhenDone && settings.PasteAutomatically)
            {
                paster.PasteIntoActiveApplication();
                ShowStatus(
                    grammarWarning is null ? "Text inserted" : "Text inserted without grammar correction",
                    grammarWarning is null
                        ? "The corrected text was pasted. The original is safe in History."
                        : "The grammar service was unavailable, so the safe raw transcript was pasted and retained.");
            }
            else
            {
                ShowStatus("Text copied", "Return to Word and press Ctrl+V. The original is safe in History.");
            }
        }
        catch (Exception exception)
        {
            if (audioPath is not null && File.Exists(audioPath))
            {
                var failedAudioPath = audioPath;
                try
                {
                    await new SessionStore(paths).SaveAsync(new DictationSession(
                        id, DateTimeOffset.UtcNow, failedAudioPath, raw, polished, exception.Message));
                }
                catch
                {
                    // Keep the original audio at its existing path if the history write also fails.
                }
            }
            ShowFailure(exception);
        }
        finally
        {
            RecordButton.IsEnabled = true;
            RecordButton.Content = "Start dictating";
            sessionLock.Release();
        }
    }

    private void SaveSetup_Click(object sender, RoutedEventArgs e)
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

        settings = settings with
        {
            VocabularyHint = VocabularyBox.Text.Trim(),
            PolishGrammar = PolishCheckBox.IsChecked == true,
        };
        settings.Save(paths.SettingsFile);
        ShowStatus(HasRequiredSecrets ? "Setup saved" : "More setup needed",
            HasRequiredSecrets ? "Easy Dictate is ready to use." : "Please enter the required API keys.");
    }

    private void CheckForUpdates_Click(object sender, RoutedEventArgs e) => CheckForUpdates();

    private void CreateSupportReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var report = SupportReport.Create(paths, settings);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{report}\"",
                UseShellExecute = true,
            });
            ShowStatus("Support report created", "Send the selected ZIP file to your support person.");
        }
        catch (Exception exception)
        {
            ShowFailure(exception);
        }
    }

    public void CheckForUpdates()
    {
        if (!Uri.TryCreate(settings.UpdateFeedUrl, UriKind.Absolute, out var feed)
            || feed.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
        {
            ShowStatus("Update feed not configured", "Set the signed App Installer URL before distributing the application.");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = $"ms-appinstaller:?source={Uri.EscapeDataString(feed.AbsoluteUri)}",
            UseShellExecute = true,
        });
    }

    private void ShowFailure(Exception exception)
    {
        Log(exception);
        ShowStatus("Easy Dictate needs attention", FriendlyError.Message(exception));
    }

    private void ShowStatus(string title, string detail)
    {
        Dispatcher.Invoke(() =>
        {
            StatusHeading.Text = title;
            StatusDetail.Text = detail;
            StatusChanged?.Invoke(this, new UserStatus(title, detail));
        });
    }

    private void Log(Exception exception)
    {
        try
        {
            File.AppendAllText(paths.LogFile, $"{DateTimeOffset.UtcNow:O} {exception}\n");
        }
        catch
        {
        }
    }

    private void DisposeServices()
    {
        hotKey.Dispose();
        recorder.Dispose();
        httpClient.Dispose();
        sessionLock.Dispose();
    }
}
