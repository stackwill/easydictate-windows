using EasyDictate.Core;
using System.Windows;

namespace EasyDictate.App;

internal static class KeyBundleImportFlow
{
    public static bool Show(Window owner, string bundlePath, CredentialStore credentials)
    {
        if (!ApiKeyBundle.IsBundle(bundlePath))
        {
            System.Windows.MessageBox.Show(owner, "That file is not a Les Joyeux Dictate setup file.", "Cannot import setup",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var dialog = new ApiKeyImportWindow(bundlePath) { Owner = owner };
        if (dialog.ShowDialog() != true || dialog.ImportedSecrets is null)
        {
            return false;
        }

        try
        {
            credentials.Write(CredentialStore.GroqTarget, dialog.ImportedSecrets.GroqApiKey);
            credentials.Write(CredentialStore.OpenRouterTarget, dialog.ImportedSecrets.OpenRouterApiKey);
            return true;
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(owner, FriendlyError.Message(exception), "Could not save setup",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
