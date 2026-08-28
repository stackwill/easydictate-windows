# Instructions for future development sessions

This file is the mandatory starting point for anyone—human or automated—changing Les Joyeux Dictate. Read it completely, then read `docs/DEPLOYMENT_STATE.md` and the relevant sections of `docs/MAINTAINER_RUNBOOK.md` before editing, releasing, provisioning, or operating the backend.

## Product promise

Les Joyeux Dictate is intended for non-technical Windows users. After the initial installer and one-time setup code, dictation must work without manual key entry or routine maintenance. The app is either visible in the taskbar or closed; it must not disappear into the notification tray. Automatic paste is enabled by default and remains optional. Settings must use plain, reassuring language and hide provider-specific detail from normal users.

## Non-negotiable security rules

- Never print, log, commit, place in command arguments, or copy into documentation either provider key.
- Provider keys on Windows belong in Windows Credential Manager targets `EasyDictate/Groq` and `EasyDictate/OpenRouter` only.
- Backend keys belong only in `/home/will/.local/share/reallycool-backend/data`, with directory mode `700` and key-file mode `600`.
- Transfer keys with `tools/ReallyCool.Provisioner`; it uses SSH standard input. Do not replace this with command-line arguments or a public administrative API.
- Setup codes are four independently generated EFF-list words, short-lived, single-use, and sent only to their intended recipient. Never commit or retain a code in notes.
- Keep backend administration SSH-only. Do not add public routes for creating codes, rotating keys, publishing releases, viewing logs, or changing configuration.
- Keep update versions immutable. Never overwrite or silently republish an existing SemVer version.
- Do not weaken Host filtering, request-size limits, rate limiting, security headers, systemd hardening, device-bound encryption, or atomic file promotion without an explicit security review.
- The installer is currently unsigned. Never describe it as signed. Code signing is required before wider or long-term distribution.

## Required lifecycle for every change

Every stage is a gate. Record evidence in the task or pull request before moving to the next stage.

1. **Orient:** inspect `git status`, current branch, `docs/DEPLOYMENT_STATE.md`, relevant code, and existing user changes. Confirm whether the work affects the app, backend, enrollment protocol, installer, or release pipeline.
2. **Threat and failure review:** for changes involving credentials, enrollment, networking, updates, installer behaviour, or native input, state likely abuse cases and failure modes before implementation.
3. **Implement narrowly:** preserve user changes, avoid unrelated cleanup, and maintain backwards compatibility unless a migration is deliberately designed.
4. **Local verification:** run the core checks and Release build. On Windows use `scripts/verify-windows.ps1` when practical. Test the changed behaviour, not only compilation.
5. **Security verification:** run `dotnet list EasyDictate.sln package --vulnerable --include-transitive` for dependency changes. Search tracked and untracked source files for accidental secrets. Confirm logs and errors contain no dictated text or keys.
6. **Git checkpoint:** review `git diff`, run `git diff --check`, commit a coherent change, and push it. Never release a dirty worktree. Do not rewrite shared history.
7. **CI gate:** confirm the pushed commit's Windows build completes successfully. A local build does not replace this gate.
8. **Release gate:** only when a customer release is intended, select a new SemVer greater than the public feed and run `scripts/publish-server-release.ps1`. For the current unsigned pilot, `-AllowUnsigned` must be passed deliberately.
9. **Production verification:** verify `/healthz`, `/download`, the Velopack feed, package checksum download, backend service state, permissions, and the feature changed. For enrollment changes, use the provisioner's live `--verify` mode without displaying credentials.
10. **Update the ledger:** update `docs/DEPLOYMENT_STATE.md` in the same development cycle with commit, app version, backend version, verification evidence, and remaining risks. Commit and push that documentation.

Do not claim completion if a required gate was skipped. State exactly what was not tested and why.

## Source-of-truth boundaries

- GitHub `main`: source code and review history.
- GitHub Actions: independent Windows build verification; it does not publish customer releases.
- `https://reallycool.lol`: customer installer, Velopack update feed, health check, and setup-code redemption.
- `will@192.168.1.35`: SSH administration for the backend LXC.
- `192.168.1.109`: current Cloudflare Tunnel LXC address. It must have a static reservation before origin firewall rules depend on it.
- The backend is not in the transcription path after setup. Configured clients call Groq and OpenRouter directly, so backend downtime pauses only new enrollment and updates.

## Minimum commands

```powershell
# Local verification
.\scripts\verify-windows.ps1
.\.dotnet\dotnet.exe list EasyDictate.sln package --vulnerable --include-transitive

# Live enrollment test; never prints keys
.\.dotnet\dotnet.exe run --project tools\ReallyCool.Provisioner -- --verify will@192.168.1.35

# Publish a deliberately unsigned pilot release; VERSION must be new
.\scripts\publish-server-release.ps1 -Version VERSION -AllowUnsigned
```

Backend administration and recovery commands are maintained in `docs/MAINTAINER_RUNBOOK.md`. Current production facts and blockers are maintained only in `docs/DEPLOYMENT_STATE.md`; update that ledger rather than copying mutable state into this file.
