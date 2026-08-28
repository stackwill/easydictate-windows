# Packaging and releases

This page is a packaging summary. The mandatory release gates and clean-install/update test are defined in [`AGENTS.md`](../AGENTS.md) and [`docs/MAINTAINER_RUNBOOK.md`](../docs/MAINTAINER_RUNBOOK.md); current public versions are recorded in [`docs/DEPLOYMENT_STATE.md`](../docs/DEPLOYMENT_STATE.md).

Velopack supplies the Windows installer and update engine. `reallycool.lol` is the customer-facing source of truth; GitHub is only source control and CI.

## Publish a release

1. Finish testing and commit every change on `main`.
2. Choose a version greater than every published version.
3. From PowerShell run:

   ```powershell
   .\scripts\publish-server-release.ps1 -Version 0.2.0 -AllowUnsigned
   ```

The script refuses a dirty worktree, runs tests and a Release build, makes the self-contained installer and update packages, uploads them over SSH, asks the backend to validate and atomically promote the release, then verifies the public feed and installer URL. It downloads the preceding feed first so Velopack can produce efficient deltas.

Customers install from `https://reallycool.lol/download`. Installed copies check `https://reallycool.lol/updates`. An update downloaded in the background is applied on the next launch; the visible update button can apply it immediately.

## Rollback and recovery

Never overwrite an already published version. Revert the bad code in Git, test it, give it a higher version, and publish it normally. Existing settings, history, and Windows Credential Manager entries survive updates.

The backend promotes package files before feed metadata. A failed upload therefore remains invisible to clients. Keep the server data directory backed up, especially `releases`, `enrollments.json`, and the two provider-key files.

## Signing status

The pilot is deliberately unsigned, so Windows displays an unknown-publisher warning. `-AllowUnsigned` makes that exception explicit. Before wider or long-term distribution, add a trusted code-signing certificate and make the release script require a successful signature before upload.
