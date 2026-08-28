# Les Joyeux Dictate for Windows

An accessible Windows companion for dictating into Microsoft Word and other publishing applications.

Maintainers and future development sessions must begin with [`AGENTS.md`](AGENTS.md), then consult the [maintainer runbook](docs/MAINTAINER_RUNBOOK.md) and [deployment-state ledger](docs/DEPLOYMENT_STATE.md). Those documents define the mandatory development, security, release, verification, and handoff gates.

## First-release workflow

1. Start Les Joyeux Dictate. Its window remains in the taskbar until you close it.
2. Put the caret in Word (or another editor).
3. Press **Ctrl+Alt+Space** to start recording.
4. Press **Ctrl+Alt+Space** again to stop.
5. Les Joyeux Dictate transcribes with Groq Whisper Large V3, conservatively corrects grammar through OpenRouter, and pastes the result at the caret.

The raw transcript and polished transcript are both retained in `%LOCALAPPDATA%\EasyDictate\History`. Audio is retained when a request fails, so a network failure does not destroy a recording.

## How insertion works

Les Joyeux Dictate does not require a Microsoft Word plugin. When transcription finishes it:

1. writes the polished text to the Windows Unicode clipboard;
2. retries briefly if another program has temporarily locked the clipboard;
3. sends the normal **Ctrl+V** keystroke to whichever application still has focus.

This is deliberately application-independent and should work in Word, LibreOffice Writer, browser editors, and most publishing software. If Windows blocks synthetic input, the text remains on the clipboard and can be inserted manually with **Ctrl+V**.

Use the global shortcut while the caret is in the document for automatic insertion. The large button in the Les Joyeux Dictate window copies the result without auto-pasting, because clicking the button gives the app keyboard focus.

## Required secrets

On first launch, most recipients open **Settings** and enter the one-time setup code supplied by the maintainer. Manual entry remains available behind the advanced connection-details section for recovery:

- a Groq API key for speech recognition;
- an OpenRouter API key for grammar correction.

They are stored in Windows Credential Manager, not in the JSON settings file.

For a recipient, create a short-lived, four-word, single-use setup code on the backend:

```powershell
ssh will@192.168.1.35 "REALLYCOOL_DATA_DIR=/home/will/.local/share/reallycool-backend/data /home/will/.local/share/reallycool-backend/app/reallycool-backend create-code 1"
```

Send the code to its intended recipient. They paste it into **Settings** and select **Complete setup**. The app redeems it over HTTPS, verifies and decrypts the device-bound response, then places the connection details in Windows Credential Manager. The code expires after one hour and cannot configure a second device. Provider keys remain recoverable by an administrator or malware running as that Windows user, so rotate them if a device is compromised.

Settings also contains a **Custom system prompt** for replacements, preferred spellings, names, style rules, and other manuscript context. It is appended to the built-in editing prompt inside explicit user-input delimiters. Automatic paste is enabled by default and can be turned off there. Optional verbose logging records processing steps and timings without recording API keys or dictated text.

## Build from macOS

Install .NET 8, then run:

```bash
./build.sh
```

The core library and its dependency-free tests run on macOS. The WPF application is cross-compiled for `win-x64`; microphone, hotkey, paste, startup, and installer smoke tests require Windows 10 22H2 or Windows 11.

Every push is also built on a `windows-2022` GitHub Actions runner. Customer releases are deliberately published from a controlled Windows administrator machine to the private backend.

## Windows smoke test

On a clean Windows test account:

1. Install from `https://reallycool.lol/download`, then enter a fresh setup code in Settings.
2. Open Word or LibreOffice Writer and place the caret in a blank document.
3. Exercise a short dictation, a 2-minute dictation, proper names, and a deliberate network failure.
4. Confirm the raw and polished files exist in History.
5. Confirm **Check for updates** reports the current version or downloads a newer test release.

## Updates

The app uses Velopack with `reallycool.lol` as its installer host and update feed. Run the controlled release script with a new SemVer version to test, package, upload, atomically promote, and verify a release. Installed copies check the feed in the background, verify downloaded packages, and install a ready update before the next launch. The **Check for updates** button can restart immediately after downloading.

The installer is deliberately unsigned for now, so Windows will display an unknown-publisher warning. See `packaging/README.md` for the exact release and rollback procedure.
