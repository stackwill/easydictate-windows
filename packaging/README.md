# Packaging and releases

The repository uses Velopack and GitHub Releases. GitHub hosts both the installer and the update feed, so no separate server or Microsoft Store account is required.

## Normal release

1. Make sure `main` is green and test the app on Windows.
2. Choose a new SemVer version, such as `0.2.0`.
3. Create and push an annotated tag:

   ```powershell
   git tag -a v0.2.0 -m "Les Joyeux Dictate 0.2.0"
   git push origin v0.2.0
   ```

4. The **Publish Windows release** workflow tests the entire solution, produces a self-contained `win-x64` app, creates the unsigned Setup executable and delta packages, and publishes them to GitHub Releases.
5. Install that Setup executable on a clean Windows account and test one update from the previous release before sharing it widely.

The workflow can also be started manually with an explicit version. This is useful for recovery, but tags are the normal auditable release route.

## Update behaviour

Installed copies check the repository's stable GitHub Releases in the background. A downloaded update is installed before the next app startup. The visible **Check for updates** button also allows an immediate restart. Portable development builds deliberately cannot update themselves.

Releasing a newer version is the normal rollback mechanism: revert the unwanted code in Git, assign a version greater than the bad release, and publish it. User settings, credentials, and dictation history live outside the installation directory and survive updates.

## Signing status

Packages are intentionally unsigned for now. Windows will show an unknown-publisher warning. Do not describe the installer as signed or bypass Windows security settings. Code signing can be added later through Velopack's signing options without changing the update host.
