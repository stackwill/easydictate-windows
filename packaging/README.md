# Packaging and update release checklist

The checked-in XML files are templates; do not distribute them with placeholder URLs or publisher values.

1. Build and smoke-test the `win-x64` publish output on Windows.
2. Create the four PNG assets named by `Package.appxmanifest.template`.
3. Set one permanent signing publisher and use it for every release.
4. Replace the primary and fallback HTTPS update locations.
5. Pack with the Windows SDK `MakeAppx.exe` and sign with `SignTool.exe`.
6. Upload the versioned MSIX first, then atomically replace the `.appinstaller` file.
7. Verify a machine on the previous version updates both automatically and through **Check for updates**.
8. Keep the preceding signed MSIX available so an emergency lower-version rollback can be published using `ForceUpdateFromAnyVersion`.

Never update while a recording is in progress. App Installer applies the package when the application is not active; Les Joyeux Dictate's recording history remains in `%LOCALAPPDATA%` outside the install directory.
