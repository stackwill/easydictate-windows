using EasyDictate.Core;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using Velopack.Exceptions;

namespace EasyDictate.App;

public partial class MainWindow : Window
{
    private readonly AppPaths paths = AppPaths.ForCurrentUser();
    private readonly CredentialStore credentials = new();
    private readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(3) };
    private readonly WindowsAudioRecorder recorder = new();
    private readonly GlobalHotKey hotKey = new();
    private readonly ClipboardPaster paster = new();
    private readonly SemaphoreSlim sessionLock = new(1, 1);
    private readonly SemaphoreSlim updateLock = new(1, 1);
    private AppSettings settings;
    private bool recording;
    private bool pasteWhenDone;
    private IntPtr pasteTargetWindow;
    private IntPtr lastExternalWindow;
    private bool checkedDownloadsForSetup;

    public MainWindow()
    {
        InitializeComponent();
        paths.EnsureCreated();
        settings = AppSettings.Load(paths.SettingsFile);
        SourceInitialized += MainWindow_SourceInitialized;
        _ = new WindowInteropHelper(this).EnsureHandle();
        Deactivated += (_, _) => Dispatcher.BeginInvoke(CaptureExternalWindow);
        Loaded += MainWindow_Loaded;
        Closed += (_, _) => DisposeServices();

        if (!HasRequiredSecrets)
        {
            ShowStatus("Setup needed", "Download the encrypted setup file, or open Settings to add the API keys.");
        }

        AppLog.Verbose(paths, settings, $"Application started. Version={Environment.Version}; OS={Environment.OSVersion}.");
    }

    public bool HasRequiredSecrets =>
        !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.GroqTarget))
        && (!settings.PolishGrammar || !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.OpenRouterTarget)));

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(TryImportDownloadedSetup);
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        try
        {
            hotKey.Register(source, ToggleFromHotKeyAsync);
            AppLog.Verbose(paths, settings, "Global shortcut Ctrl+Alt+Space registered.");
        }
        catch (Exception exception)
        {
            AppLog.Error(paths, exception);
            ShowStatus("Shortcut unavailable", "Ctrl+Alt+Space is already in use. The large recording button still works.");
        }
    }

    private async void ToggleFromHotKeyAsync()
    {
        await ToggleRecordingAsync();
    }

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        await ToggleRecordingAsync();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        AppLog.Verbose(paths, settings, "Settings opened.");
        var settingsWindow = new SettingsWindow(paths, credentials, settings) { Owner = this };
        if (settingsWindow.ShowDialog() == true)
        {
            settings = settingsWindow.UpdatedSettings;
            ShowStatus(
                HasRequiredSecrets ? "Settings saved" : "More setup needed",
                HasRequiredSecrets ? "Ready when you are." : "Add the required API keys in Settings.");
        }
    }

    private void TryImportDownloadedSetup()
    {
        if (checkedDownloadsForSetup || HasRequiredSecrets)
        {
            return;
        }

        checkedDownloadsForSetup = true;
        var bundlePath = KeyBundleDiscovery.FindNewestInDownloads();
        if (bundlePath is null)
        {
            return;
        }

        ShowStatus("Setup file found", "Enter the PIN to import your API keys securely.");
        if (KeyBundleImportFlow.Show(this, bundlePath, credentials))
        {
            ShowStatus("Setup complete", "Les Joyeux Dictate is ready when you are.");
            AppLog.Verbose(paths, settings, "Encrypted setup file imported from Downloads.");
        }
        else
        {
            ShowStatus("Setup needed", "Open Settings when you are ready to import the encrypted setup file.");
        }
    }

    private async Task ToggleRecordingAsync()
    {
        if (recording)
        {
            await FinishRecordingAsync();
            return;
        }

        if (!HasRequiredSecrets)
        {
            ShowStatus("Setup needed", "Import the encrypted setup file, or add the API keys in Settings.");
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
            pasteWhenDone = settings.PasteAutomatically;
            pasteTargetWindow = pasteWhenDone ? ResolvePasteTarget() : IntPtr.Zero;
            recorder.Start(new SessionStore(paths).NewAudioPath());
            recording = true;
            RecordButton.Content = "Stop and transcribe";
            ShowStatus("Recording", "Speak clearly. Press Ctrl+Alt+Space again when finished.");
            AppLog.Verbose(paths, settings, "Recording started.");
            System.Media.SystemSounds.Asterisk.Play();
        }
        catch (Exception exception)
        {
            sessionLock.Release();
            ShowFailure(exception);
        }
    }

    private async Task FinishRecordingAsync()
    {
        recording = false;
        RecordButton.IsEnabled = false;
        RecordButton.Content = "Working…";
        ShowStatus("Transcribing", "Your recording is safe. This may take a few seconds.");
        AppLog.Verbose(paths, settings, "Recording stopped; transcription started.");
        System.Media.SystemSounds.Beep.Play();

        var timer = Stopwatch.StartNew();
        string? audioPath = null;
        string raw = string.Empty;
        string? polished = null;
        string? grammarWarning = null;
        var id = SessionStore.NewId();
        try
        {
            audioPath = recorder.CurrentAudioPath;
            audioPath = await recorder.StopAsync();
            AppLog.Verbose(paths, settings, $"Audio capture completed after {timer.ElapsedMilliseconds} ms.");

            var transcriptionTimer = Stopwatch.StartNew();
            raw = await new TranscriptionClient(httpClient).TranscribeAsync(
                audioPath,
                credentials.Read(CredentialStore.GroqTarget)!,
                settings);
            AppLog.Verbose(paths, settings,
                $"Transcription completed in {transcriptionTimer.ElapsedMilliseconds} ms; characters={raw.Length}.");

            polished = raw;
            if (settings.PolishGrammar)
            {
                var grammarTimer = Stopwatch.StartNew();
                try
                {
                    polished = await new GrammarClient(httpClient).PolishAsync(
                        raw,
                        credentials.Read(CredentialStore.OpenRouterTarget)!,
                        settings.GrammarModel,
                        settings.CustomSystemPrompt);
                    AppLog.Verbose(paths, settings,
                        $"Grammar correction completed in {grammarTimer.ElapsedMilliseconds} ms; characters={polished.Length}.");
                }
                catch (Exception grammarException)
                {
                    grammarWarning = grammarException.Message;
                    AppLog.Error(paths, grammarException);
                }
            }

            await new SessionStore(paths).SaveAsync(new DictationSession(
                id, DateTimeOffset.UtcNow, audioPath, raw, polished, grammarWarning));
            new SessionStore(paths).Trim(settings.HistoryLimit);
            AppLog.Verbose(paths, settings, $"Session {id} saved; total processing time={timer.ElapsedMilliseconds} ms.");

            TranscriptBox.Text = polished;
            paster.Copy(polished);
            if (pasteWhenDone && paster.TryPasteIntoWindow(pasteTargetWindow))
            {
                ShowStatus(
                    grammarWarning is null ? "Text inserted" : "Text inserted without grammar correction",
                    grammarWarning is null
                        ? "The corrected text was pasted."
                        : "The writing service was unavailable, so the raw transcript was pasted.");
                AppLog.Verbose(paths, settings, "Text copied and paste keystroke sent.");
            }
            else
            {
                ShowStatus("Text copied", "Return to your document and press Ctrl+V.");
                AppLog.Verbose(paths, settings, "Text copied to clipboard.");
            }
        }
        catch (Exception exception)
        {
            if (audioPath is not null && File.Exists(audioPath))
            {
                try
                {
                    await new SessionStore(paths).SaveAsync(new DictationSession(
                        id, DateTimeOffset.UtcNow, audioPath, raw, polished, exception.Message));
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

    private void CaptureExternalWindow()
    {
        var activeWindow = paster.GetActiveWindow();
        if (activeWindow != IntPtr.Zero && !paster.IsApplicationWindow(activeWindow))
        {
            lastExternalWindow = activeWindow;
        }
    }

    private IntPtr ResolvePasteTarget()
    {
        var activeWindow = paster.GetActiveWindow();
        return activeWindow != IntPtr.Zero && !paster.IsApplicationWindow(activeWindow)
            ? activeWindow
            : lastExternalWindow;
    }

    private void CheckForUpdates_Click(object sender, RoutedEventArgs e) => CheckForUpdates();

    public void CheckForUpdates() => _ = CheckForUpdatesAsync(silent: false);

    public void CheckForUpdatesSilently() => _ = CheckForUpdatesAsync(silent: true);

    private async Task CheckForUpdatesAsync(bool silent)
    {
        if (!await updateLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            AppLog.Verbose(paths, settings, $"Update check requested. Silent={silent}.");
            var manager = UpdateService.CreateManager();
            if (!manager.IsInstalled)
            {
                if (!silent)
                {
                    ShowStatus("Updates require the installed app", "This development build cannot update itself. Install Les Joyeux Dictate using Setup.exe first.");
                }
                return;
            }

            if (!silent)
            {
                ShowStatus("Checking for updates", "Contacting GitHub Releases...");
            }

            var update = await manager.CheckForUpdatesAsync();
            if (update is null)
            {
                if (!silent)
                {
                    ShowStatus("Les Joyeux Dictate is up to date", $"You have version {manager.CurrentVersion}.");
                }
                return;
            }

            var version = update.TargetFullRelease.Version;
            if (!silent)
            {
                ShowStatus("Downloading update", $"Version {version} is downloading from GitHub.");
            }

            await manager.DownloadUpdatesAsync(update, progress =>
            {
                if (!silent)
                {
                    ShowStatus("Downloading update", $"Version {version}: {progress}% complete.");
                }
            });

            AppLog.Verbose(paths, settings, $"Update {version} downloaded and verified.");
            if (silent)
            {
                ShowStatus("An update is ready", "It will be installed automatically the next time Les Joyeux Dictate starts.");
                return;
            }

            ShowStatus("Update ready", $"Version {version} has downloaded safely.");
            var restart = System.Windows.MessageBox.Show(
                this,
                "The update is ready. Restart Les Joyeux Dictate now to install it?",
                "Update ready",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (restart == MessageBoxResult.Yes)
            {
                manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
            }
        }
        catch (NotInstalledException)
        {
            if (!silent)
            {
                ShowStatus("Updates require the installed app", "This development build cannot update itself. Install Les Joyeux Dictate using Setup.exe first.");
            }
        }
        catch (Exception exception)
        {
            AppLog.Error(paths, exception);
            if (!silent)
            {
                ShowStatus("Could not check for updates", "Check your internet connection and try again.");
            }
        }
        finally
        {
            updateLock.Release();
        }
    }

    private void ShowFailure(Exception exception)
    {
        AppLog.Error(paths, exception);
        ShowStatus("Les Joyeux Dictate needs attention", FriendlyError.Message(exception));
    }

    private void ShowStatus(string title, string detail)
    {
        Dispatcher.Invoke(() =>
        {
            StatusHeading.Text = title;
            StatusDetail.Text = detail;
        });
    }

    private void DisposeServices()
    {
        AppLog.Verbose(paths, settings, "Application services stopping.");
        hotKey.Dispose();
        recorder.Dispose();
        httpClient.Dispose();
        sessionLock.Dispose();
    }
}
