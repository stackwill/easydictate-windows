# Easy Dictate for Windows

Native Windows companion for dictating into Microsoft Word and other publishing applications.

## First-release workflow

1. Start Easy Dictate. It remains available in the notification area.
2. Put the caret in Word (or another editor).
3. Press **Ctrl+Alt+Space** to start recording.
4. Press **Ctrl+Alt+Space** again to stop.
5. Easy Dictate transcribes with Groq Whisper Large V3, conservatively corrects grammar through OpenRouter, and pastes the result at the caret.

The raw transcript and polished transcript are both retained in `%LOCALAPPDATA%\EasyDictate\History`. Audio is retained when a request fails, so a network failure does not destroy a recording.

## How insertion works

Easy Dictate does not require a Microsoft Word plugin. When transcription finishes it:

1. writes the polished text to the Windows Unicode clipboard;
2. retries briefly if another program has temporarily locked the clipboard;
3. sends the normal **Ctrl+V** keystroke to whichever application still has focus.

This is deliberately application-independent and should work in Word, LibreOffice Writer, browser editors, and most publishing software. If Windows blocks synthetic input, the text remains on the clipboard and can be inserted manually with **Ctrl+V**.

Use the global shortcut while the caret is in the document for automatic insertion. The large button in the Easy Dictate window copies the result without auto-pasting, because clicking the button necessarily gives Easy Dictate itself the keyboard focus.

## Required secrets

On first launch, enter:

- a Groq API key for speech recognition;
- an OpenRouter API key for grammar correction.

They are stored in Windows Credential Manager, not in the JSON settings file.

## Build from macOS

Install .NET 8, then run:

```bash
./build.sh
```

The core library and its dependency-free tests run on macOS. The WPF application is cross-compiled for `win-x64`; microphone, hotkey, paste, startup, and installer smoke tests require Windows 10 22H2 or Windows 11.

Every push is also built and published on a `windows-2022` GitHub Actions runner. The resulting workflow artifact is unsigned and intended only for testing; releases for end users must use the signed MSIX update process.

## Windows smoke test

On a clean Windows test account:

1. Launch `EasyDictate.App.exe` and save both API keys.
2. Open Word or LibreOffice Writer and place the caret in a blank document.
3. Exercise a short dictation, a 2-minute dictation, proper names, and a deliberate network failure.
4. Confirm the raw and polished files exist in History.
5. Confirm **Check for updates** opens the signed App Installer feed.

## Updates

`packaging/EasyDictate.appinstaller.template` configures launch-time and background update checks with a fallback URI. Production packages must be code-signed with the same publisher identity on every release. Replace the placeholder HTTPS URLs and publisher before release.
