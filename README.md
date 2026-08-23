# Les Joyeux Dictate for Windows

An accessible Windows companion for dictating into Microsoft Word and other publishing applications.

## First-release workflow

1. Start Les Joyeux Dictate. It remains available in the notification area without sending routine pop-up notifications.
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

On first launch, open **Settings** and enter:

- a Groq API key for speech recognition;
- an OpenRouter API key for grammar correction.

They are stored in Windows Credential Manager, not in the JSON settings file.

For a recipient who should not have to type the keys, create an encrypted setup file on the sender's computer:

```powershell
dotnet run --project tools/LesJoyeuxDictate.KeyBundle -- "C:\path\to\output-folder"
```

The tool privately prompts for both API keys and a PIN or passphrase, then creates a file with a random extension. Send the file and the PIN by separate routes. A recipient can choose **Select encrypted setup file** in Settings. When keys are missing, the app also looks for a valid setup file in Downloads and offers the PIN prompt automatically. After decryption, the keys are placed in Windows Credential Manager.

The filename and its unusual extension are camouflage, not security. Encryption uses AES-256-GCM with a key derived solely from the PIN/passphrase using PBKDF2-SHA256 (600,000 iterations). Prefer a long, unique passphrase: a six-digit numeric PIN can still be guessed offline by someone who obtains the file. The app never deletes the downloaded setup file automatically.

Settings also contains a **Custom system prompt** for replacements, preferred spellings, names, style rules, and other manuscript context. It is appended to the built-in editing prompt inside explicit user-input delimiters. Automatic paste is enabled by default and can be turned off there. Optional verbose logging records processing steps and timings without recording API keys or dictated text.

## Build from macOS

Install .NET 8, then run:

```bash
./build.sh
```

The core library and its dependency-free tests run on macOS. The WPF application is cross-compiled for `win-x64`; microphone, hotkey, paste, startup, and installer smoke tests require Windows 10 22H2 or Windows 11.

Every push is also built and published on a `windows-2022` GitHub Actions runner. The resulting workflow artifact is unsigned and intended only for testing; releases for end users must use the signed MSIX update process.

## Windows smoke test

On a clean Windows test account:

1. Launch `LesJoyeuxDictate.exe`, open Settings, and save both API keys.
2. Open Word or LibreOffice Writer and place the caret in a blank document.
3. Exercise a short dictation, a 2-minute dictation, proper names, and a deliberate network failure.
4. Confirm the raw and polished files exist in History.
5. Confirm **Check for updates** opens the signed App Installer feed.

## Updates

`packaging/EasyDictate.appinstaller.template` configures launch-time and background update checks with a fallback URI. Production packages must be code-signed with the same publisher identity on every release. Replace the placeholder HTTPS URLs and publisher before release.
