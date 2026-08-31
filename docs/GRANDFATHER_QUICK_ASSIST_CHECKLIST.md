# Grandfather Quick Assist installation checklist

Use this for the first installation on a clean Windows computer. The aim is to finish with one reliable dictation workflow, not to explain the underlying services.

## Before the call

- Confirm the computer is 64-bit Windows 10 or Windows 11 and has a working microphone.
- Confirm Quick Assist is working and the computer can open `https://reallycool.lol/healthz`.
- Confirm `https://reallycool.lol/download` downloads the current installer.
- Generate a fresh four-word setup code immediately before the call with `ssh will@192.168.1.35 ~/.local/bin/new-setup-code.sh`. It expires after one hour and works once.
- Keep the code-generation command ready in case a replacement is needed. Generate a replacement only after abandoning the first code. Never retain either code in notes or screenshots.
- Close apps that could use the global `Ctrl+Alt+Space` shortcut.
- Because the pilot installer is unsigned, expect the browser and Windows SmartScreen to warn that it is uncommon. Verify the download is from `reallycool.lol`; do not describe it as signed.

## Install and set up

1. In the remote browser, enter `https://reallycool.lol/download` directly.
2. Download and run the installer. If Windows shows the expected unsigned-app warning, verify the app name and source before choosing the option to run it.
3. Confirm **Les Joyeux Dictate** opens visibly in the taskbar. Closing its window must close the app; it must not disappear into the notification tray.
4. Open **Settings**. Enter all four setup words, separated by spaces or hyphens, and choose **Complete setup** once.
5. Wait for **Setup complete. You are ready to dictate.** Do not retry the same code after success because it is single-use.
6. Leave **Paste text automatically into the previous app** enabled. Leave grammar correction enabled.
7. Save settings and close the Settings window.

## Acceptance test

1. Open Notepad and click in a blank document.
2. Press `Ctrl+Alt+Space`, speak one short sentence for at least three seconds, then press the shortcut again.
3. Allow up to 75 seconds for transcription. Confirm the sentence appears in Notepad and under **Most recent text**.
4. Repeat once using the large **Start dictating** button. Before starting, click Notepad once so it is the remembered paste target.
5. Turn automatic paste off temporarily, dictate once, and confirm the text is copied but not inserted. Press `Ctrl+V` to confirm the clipboard fallback. Turn automatic paste back on.
6. Close the app with its window close button and reopen it from the Start menu. Confirm setup is still complete and a short dictation still works.
7. Choose **Check for updates** and confirm the app reports that it is current or downloads the offered update without losing setup.

The installation passes only if all seven checks work on the clean machine.

## Common mistakes and immediate recovery

| What happens | What to do |
| --- | --- |
| Setup says the code could not be used | Check all four words. Codes are one-use and expire after one hour; generate a new one instead of repeatedly retrying. |
| Setup says too many attempts were made | Stop retrying for five minutes, confirm the words, then use a fresh code. |
| The shortcut does nothing | Another app may own `Ctrl+Alt+Space`. Use the large recording button; the app displays a clear shortcut warning. |
| No speech was recorded | Check the microphone is connected, unmuted, and selected as the Windows default input; speak for several seconds. |
| It stays on Transcribing | Wait up to 75 seconds. The app then reports a timeout and keeps the audio for diagnosis. Check internet access and retry once. |
| Text is visible but was not inserted | Return to the document and press `Ctrl+V`. The text remains in **Most recent text** and on the clipboard. |
| Grammar correction fails | The raw transcript is still used. Continue working and send the displayed error reference later. |
| A setup/update service is unavailable | Existing configured dictation still works because it contacts the speech services directly. Retry setup or update later. |
| An error repeats | Choose **Copy error details** and send the copied report to the maintainer. It includes a reference and log location, but not keys, setup codes, or dictated text. |

## Before ending Quick Assist

- Pin Les Joyeux Dictate to Start or the taskbar if that helps the user find it.
- Leave the app open and ready, with automatic paste enabled.
- Make sure the user can demonstrate starting, stopping, and finding **Most recent text** without help.
- Explain only the fallback: “If it does not paste, press Ctrl+V. If an error repeats, copy the error details and send them to me.”
- End Quick Assist without retaining the setup code or screenshots containing it.
