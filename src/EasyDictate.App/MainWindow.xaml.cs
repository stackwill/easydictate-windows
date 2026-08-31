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
    private readonly HttpClient httpClient = new() { Timeout = Timeout.InfiniteTimeSpan };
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
    private string? lastErrorDetails;

    public MainWindow()
    {
        InitializeComponent();
        paths.EnsureCreated();
        settings = SafeSettingsLoader.Load(paths, out var settingsWarning);
        SourceInitialized += MainWindow_SourceInitialized;
        _ = new WindowInteropHelper(this).EnsureHandle();
        Deactivated += (_, _) => Dispatcher.BeginInvoke(CaptureExternalWindow);
        Closed += (_, _) => DisposeServices();

        if (settingsWarning is not null)
        {
            ShowError(settingsWarning, "Settings were reset safely",
                "The saved settings file was unreadable, so safe defaults are being used. Your history and setup details were not removed.");
        }
        else
        {
            try
            {
                if (!HasRequiredSecrets)
                {
                    ShowStatus("Setup needed", "Open Settings and enter your setup code.");
                }
            }
            catch (Exception exception)
            {
                ShowFailure(exception, "Reading saved setup details");
            }
        }

        AppLog.Info(paths, $"Application started. AppVersion={GetType().Assembly.GetName().Version}; OS={Environment.OSVersion}.");
    }

    public bool HasRequiredSecrets =>
        !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.GroqTarget))
        && (!settings.PolishGrammar || !string.IsNullOrWhiteSpace(credentials.Read(CredentialStore.OpenRouterTarget)));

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
            var report = ClientError.Capture(paths, "Registering Ctrl+Alt+Space", exception);
            ShowError(report, "Shortcut unavailable",
                "Ctrl+Alt+Space is already in use. Use the large recording button instead.");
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
        OpenSettings();
    }

    private void OpenSettings()
    {
        try
        {
            AppLog.Verbose(paths, settings, "Settings opened.");
            var settingsWindow = new SettingsWindow(paths, credentials, settings) { Owner = this };
            if (settingsWindow.ShowDialog() == true)
            {
                settings = settingsWindow.UpdatedSettings;
                ShowStatus(
                    HasRequiredSecrets ? "Settings saved" : "More setup needed",
                    HasRequiredSecrets ? "Ready when you are." : "Enter your setup code in Settings.");
            }
        }
        catch (Exception exception)
        {
            ShowFailure(exception, "Opening or saving settings");
        }
    }

    private async Task ToggleRecordingAsync()
    {
        if (recording)
        {
            await FinishRecordingAsync();
            return;
        }

        try
        {
            if (!HasRequiredSecrets)
            {
                ShowStatus("Setup needed", "Open Settings and enter your four-word setup code.");
                Show();
                Activate();
                return;
            }
        }
        catch (Exception exception)
        {
            ShowFailure(exception, "Reading saved setup details");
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
            ShowFailure(exception, "Starting microphone recording");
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
        ClientErrorReport? grammarReport = null;
        var id = SessionStore.NewId();
        try
        {
            audioPath = recorder.CurrentAudioPath;
            audioPath = await recorder.StopAsync();
            AppLog.Verbose(paths, settings, $"Audio capture completed after {timer.ElapsedMilliseconds} ms.");

            var transcriptionTimer = Stopwatch.StartNew();
            using var transcriptionTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            raw = await new TranscriptionClient(httpClient).TranscribeAsync(
                audioPath,
                credentials.Read(CredentialStore.GroqTarget)!,
                settings,
                transcriptionTimeout.Token);
            AppLog.Verbose(paths, settings,
                $"Transcription completed in {transcriptionTimer.ElapsedMilliseconds} ms; characters={raw.Length}.");

            polished = raw;
            if (settings.PolishGrammar)
            {
                var grammarTimer = Stopwatch.StartNew();
                try
                {
                    using var grammarTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                    polished = await new GrammarClient(httpClient).PolishAsync(
                        raw,
                        credentials.Read(CredentialStore.OpenRouterTarget)!,
                        settings.GrammarModel,
                        settings.CustomSystemPrompt,
                        grammarTimeout.Token);
                    AppLog.Verbose(paths, settings,
                        $"Grammar correction completed in {grammarTimer.ElapsedMilliseconds} ms; characters={polished.Length}.");
                }
                catch (Exception grammarException)
                {
                    grammarReport = ClientError.Capture(paths, "Correcting grammar and punctuation", grammarException);
                    grammarWarning = $"{grammarReport.Reference}: {grammarReport.Heading}";
                }
            }

            await new SessionStore(paths).SaveAsync(new DictationSession(
                id, DateTimeOffset.UtcNow, audioPath, raw, polished, grammarWarning));
            new SessionStore(paths).Trim(settings.HistoryLimit);
            AppLog.Verbose(paths, settings, $"Session {id} saved; total processing time={timer.ElapsedMilliseconds} ms.");

            TranscriptBox.Text = polished;
            paster.Copy(polished);
            var pasted = false;
            ClientErrorReport? pasteWarning = null;
            if (pasteWhenDone)
            {
                try
                {
                    pasted = paster.TryPasteIntoWindow(pasteTargetWindow);
                }
                catch (Exception pasteException)
                {
                    pasteWarning = ClientError.Capture(paths, "Pasting completed text", pasteException);
                }
            }

            if (pasted)
            {
                if (grammarWarning is null)
                {
                    ShowStatus("Text inserted", "The corrected text was pasted.");
                }
                else
                {
                    ShowError(grammarReport!, "Text inserted without grammar correction",
                        "The raw transcript was pasted. You can continue working, or copy the error details for help.");
                }
                AppLog.Verbose(paths, settings, "Text copied and paste keystroke sent.");
            }
            else if (pasteWarning is not null)
            {
                ShowError(pasteWarning, "Text copied, but not inserted",
                    "Return to your document and press Ctrl+V. The text is safe on the clipboard.");
            }
            else
            {
                if (grammarWarning is null)
                {
                    ShowStatus("Text copied", "Return to your document and press Ctrl+V.");
                }
                else
                {
                    ShowError(grammarReport!, "Text copied without grammar correction",
                        "Return to your document and press Ctrl+V. The raw transcript is safe on the clipboard.");
                }
                AppLog.Verbose(paths, settings, "Text copied to clipboard.");
            }
        }
        catch (Exception exception)
        {
            var report = ClientError.Capture(paths, "Processing dictation", exception);
            if (audioPath is not null && File.Exists(audioPath))
            {
                try
                {
                    await new SessionStore(paths).SaveAsync(new DictationSession(
                        id, DateTimeOffset.UtcNow, audioPath, raw, polished,
                        $"{report.Reference}: {report.Heading}"));
                }
                catch
                {
                    // Keep the original audio at its existing path if the history write also fails.
                }
            }
            ShowError(report);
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
                ShowStatus("Checking for updates", "Contacting the Les Joyeux Dictate update service...");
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
                ShowStatus("Downloading update", $"Version {version} is downloading securely.");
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
            var report = ClientError.Capture(paths, "Checking for updates", exception);
            if (!silent)
            {
                ShowError(report, "Could not check for updates",
                    "Check the internet connection and try again. Dictation will still work normally.");
            }
        }
        finally
        {
            updateLock.Release();
        }
    }

    private void ShowFailure(Exception exception, string operation)
    {
        ShowError(ClientError.Capture(paths, operation, exception));
    }

    private void ShowError(ClientErrorReport report, string? heading = null, string? message = null)
    {
        lastErrorDetails = report.SafeDetails;
        ShowStatusCore(
            heading ?? report.Heading,
            $"{message ?? report.Message} Reference: {report.Reference}",
            showErrorActions: true);
    }

    private void ShowStatus(string title, string detail)
        => ShowStatusCore(title, detail, showErrorActions: false);

    private void ShowStatusCore(string title, string detail, bool showErrorActions)
    {
        Dispatcher.Invoke(() =>
        {
            StatusHeading.Text = title;
            StatusDetail.Text = detail;
            ErrorActionsPanel.Visibility = showErrorActions ? Visibility.Visible : Visibility.Collapsed;
            CopyErrorDetailsButton.Content = "Copy error details";
        });
    }

    private void CopyErrorDetails_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(lastErrorDetails))
        {
            return;
        }

        try
        {
            Clipboard.SetText(lastErrorDetails);
            CopyErrorDetailsButton.Content = "Details copied";
        }
        catch (Exception exception)
        {
            var report = ClientError.Capture(paths, "Copying error details", exception);
            StatusDetail.Text = $"Windows could not copy the details. Open Settings and use Open log folder. Reference: {report.Reference}";
        }
    }

    private void OpenSettingsFromError_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void DisposeServices()
    {
        AppLog.Verbose(paths, settings, "Application services stopping.");
        hotKey.Dispose();
        recorder.Dispose();
        httpClient.Dispose();
        sessionLock.Dispose();
    }
}
