# Les Joyeux Dictate maintainer runbook

This is the operational source of truth for development, enrollment, releases, updates, incidents, and recovery. `AGENTS.md` defines the mandatory gates; this document explains how to satisfy them.

## Architecture

The Windows client is a .NET 8 WPF application. It records through NAudio, sends audio directly to Groq, optionally sends the transcript directly to OpenRouter, writes the result to the Unicode clipboard, and simulates `Ctrl+V` into the previously focused application. Credentials are stored per Windows user in Credential Manager.

The backend is a self-contained ASP.NET Core .NET 8 service on the backend LXC. It serves:

| Public route | Purpose | Expected exposure |
| --- | --- | --- |
| `/healthz` | Liveness and enrollment readiness, without secrets | Public |
| `/api/setup` | Rate-limited, one-time enrollment | Public POST |
| `/download` | Latest Windows installer | Public GET |
| `/updates/*` | Velopack metadata and immutable packages | Public GET |

There are no public administrative routes. Cloudflare Tunnel on `192.168.1.109` terminates public TLS for `reallycool.lol` and forwards to `http://192.168.1.35:9003`. Administration is over SSH as `will@192.168.1.35`.

## Data and trust boundaries

- Windows credentials: `EasyDictate/Groq` and `EasyDictate/OpenRouter`.
- Windows settings, logs, and history: below `%LOCALAPPDATA%\EasyDictate`.
- Backend service root: `/home/will/.local/share/reallycool-backend`.
- Active application symlink: `/home/will/.local/share/reallycool-backend/app`.
- Versioned backend builds: `/home/will/.local/share/reallycool-backend/versions`.
- Mutable backend data: `/home/will/.local/share/reallycool-backend/data`.
- Published packages: `/home/will/.local/share/reallycool-backend/data/releases`.
- Staged packages: `/home/will/.local/share/reallycool-backend/data/incoming/VERSION`.

Setup codes contain four independently selected words from EFF's 7,776-word long passphrase list, providing about 51.7 bits of randomness. The list is cached under the backend data directory and accepted only when it matches the pinned SHA-256 checksum. The setup response uses ephemeral P-256 ECDH, HKDF-SHA256, and AES-256-GCM in addition to Cloudflare HTTPS. The server stores a hash of an unused setup code. Once redeemed, the encrypted envelope is bound to that request's device public key. Provider credentials stored on an endpoint remain recoverable by an administrator or malware running as that user; device-specific provider keys are the preferred future risk reduction.

Before relying on code generation after a new backend deployment, verify the cached list and generator:

```bash
REALLYCOOL_DATA_DIR=$HOME/.local/share/reallycool-backend/data \
  $HOME/.local/share/reallycool-backend/app/reallycool-backend verify-wordlist
```

## Standard development cycle

### 1. Establish the baseline

```powershell
git status --short
git log --oneline --decorate -8
Invoke-RestMethod https://reallycool.lol/healthz
Invoke-RestMethod https://reallycool.lol/updates/releases.win.json
```

Read `docs/DEPLOYMENT_STATE.md`. Do not assume the local checkout, public client version, active backend version, and latest Git commit are identical.

### 2. Implement and test

Keep changes narrowly scoped. Run:

```powershell
.\scripts\verify-windows.ps1
.\.dotnet\dotnet.exe build EasyDictate.sln --configuration Release
git diff --check
```

For native paste changes, test on 64-bit Windows against Word, Notepad, and a browser editor. Confirm the target application still has focus, automatic paste can be disabled, and clipboard fallback works.

For user-interface changes, verify the entire main page fits without an internal page scrollbar at the supported window size, keyboard focus is visible, controls have accessible names, the title bar is light, and ordinary setup wording does not expose Groq/OpenRouter terminology.

For enrollment changes, run the live verifier after deployment:

```powershell
.\.dotnet\dotnet.exe run --project tools\ReallyCool.Provisioner -- --verify will@192.168.1.35
```

It generates and consumes a one-hour test code, decrypts the public response, and compares it with local Credential Manager values without printing them.

### 3. Security review

For dependency changes:

```powershell
.\.dotnet\dotnet.exe list EasyDictate.sln package --vulnerable --include-transitive
```

Review new endpoints for authentication, rate limiting, body limits, cache policy, Host filtering, error disclosure, and log content. Review update changes for downgrade, overwrite, partial upload, compromised-origin, and rollback behaviour. Search the worktree for actual key prefixes before committing, while excluding `.git`, build output, and release artifacts.

### 4. Commit, push, and CI

Commit only after local verification. Push `main`, then confirm the exact pushed SHA succeeds in the **Windows build** workflow. CI artifacts are unsigned test builds; they are not customer installers.

## Customer release procedure

1. Confirm `git status --short` is empty.
2. Confirm the exact HEAD commit passed Windows CI.
3. Read the public feed and choose a strictly greater SemVer version.
4. Run:

   ```powershell
   .\scripts\publish-server-release.ps1 -Version 0.2.1 -AllowUnsigned
   ```

5. The script restores pinned Velopack, runs tests, builds Release, publishes a self-contained `win-x64` app, downloads the prior feed, creates full/delta/setup outputs, uploads to a versioned incoming directory, and asks the backend to promote it.
6. The backend validates required files, JSON, size, and full-package version. It copies packages before metadata and refuses to overwrite an already published version.
7. Independently validate the feed with Velopack:

   ```powershell
   .\.dotnet\dotnet.exe tool run vpk -- download http `
     --url https://reallycool.lol/updates `
     --outputDir artifacts\feed-check
   ```

8. Install on a clean Windows test account and test an update from the immediately preceding version. This clean-install/update step is mandatory before sending a release to an important recipient.
9. Update `docs/DEPLOYMENT_STATE.md`, commit, and push the new production record.

Never rerun or overwrite the same version. If the release is wrong, revert the code, assign a higher version, and publish that as the corrective update.

## Recipient setup

Create a one-hour, four-word, single-use code:

```bash
~/.local/bin/new-setup-code.sh
```

Run that command after connecting to `will@192.168.1.35` over SSH. From Windows, the equivalent one-liner is `ssh will@192.168.1.35 ~/.local/bin/new-setup-code.sh`. The server script defaults to a one-hour lifetime. A different lifetime from 1 to 168 hours can be passed as its only argument, but keep it as short as the assisted setup permits. Send the displayed words directly to the intended recipient. They install from `https://reallycool.lol/download`, open Settings, enter the code, and choose **Complete setup**. Confirm dictation and automatic paste before ending the assisted session. Do not retain the code in tickets, notes, shell scripts, terminal transcripts, or screenshots.

## Provider-key rotation

First update the keys in the administrator's Windows Credential Manager through the app. Then run:

```powershell
.\.dotnet\dotnet.exe run --project tools\ReallyCool.Provisioner -- will@192.168.1.35
```

Verify `/healthz` reports `enrollmentReady: true`, run `--verify`, confirm permissions remain `700/600`, and rotate/revoke the old provider keys at Groq and OpenRouter. Existing recipient devices retain the previously provisioned values and must be re-enrolled or updated manually after a provider-key rotation.

## Backend deployment

Publish a self-contained `linux-x64` build into a new, never reused version directory. Upload it, mark the executable `755`, create an `app.next` symlink, atomically rename that symlink to `app`, and restart the user service. Confirm the service is active and the public health endpoint works before deleting any older build. Retain at least one known-good prior version for rollback.

Useful checks:

```bash
systemctl --user status reallycool-backend
journalctl --user -u reallycool-backend --since today
readlink -f /home/will/.local/share/reallycool-backend/app
stat -c '%a %n' /home/will/.local/share/reallycool-backend/data \
  /home/will/.local/share/reallycool-backend/data/groq.key \
  /home/will/.local/share/reallycool-backend/data/openrouter.key
```

Rollback is an atomic symlink switch to the last known-good directory followed by `systemctl --user restart reallycool-backend`. Do not roll back the mutable `data` directory unless recovering from a verified backup and the impact on setup codes/releases is understood.

## Monitoring and failure diagnosis

| Symptom | Likely area | First checks |
| --- | --- | --- |
| Existing users cannot dictate | Groq/OpenRouter, local network, Windows credentials | App debug log; provider status; Credential Manager |
| New setup fails | Backend, Cloudflare route, expired/used code | `/healthz`; service log; create a fresh one-hour code |
| Updates fail but dictation works | Velopack feed or backend release files | `/updates/releases.win.json`; Velopack download check |
| Public site is unavailable | Cloudflare Tunnel or backend service | Tunnel LXC; user systemd service; port 9003 |
| Automatic paste fails | Focus capture, Windows input policy, architecture layout | Clipboard contents; target focus; x64 smoke test |

The app deliberately continues dictating after backend failure because provider calls are direct. Do not “fix” an enrollment/update outage by routing all dictation through the backend without a new privacy, availability, cost, and abuse-control design.

## Backup and incident response

Back up the backend `data` directory encrypted and access-controlled. The critical items are `groq.key`, `openrouter.key`, `enrollments.json`, and `releases`. A same-LXC copy protects against operator mistakes but not host or storage loss.

If a provider key may be exposed: revoke it at the provider first, configure the replacement on the backend, and re-enroll affected devices. If the release server may be compromised: stop release serving, preserve logs, rotate SSH credentials, rebuild the LXC from trusted source, and publish a higher corrective version only after trust is restored. Because the pilot packages are unsigned, a compromised update origin is a serious risk; prioritize code signing.
