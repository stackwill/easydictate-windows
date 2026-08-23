using EasyDictate.Core;
using System.IO;
using System.Windows;

namespace EasyDictate.App;

public partial class ApiKeyImportWindow : Window
{
    private readonly string bundlePath;

    public ApiKeyImportWindow(string bundlePath)
    {
        InitializeComponent();
        this.bundlePath = bundlePath;
        FileNameText.Text = Path.GetFileName(bundlePath);
        Loaded += (_, _) => PinBox.Focus();
    }

    public ApiKeyBundleSecrets? ImportedSecrets { get; private set; }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (PinBox.Password.Length < 6)
        {
            ErrorText.Text = "The setup PIN must be at least 6 characters.";
            return;
        }

        ImportButton.IsEnabled = false;
        ErrorText.Text = "Checking setup file…";
        var pin = PinBox.Password;
        try
        {
            ImportedSecrets = await Task.Run(() => ApiKeyBundle.Decrypt(bundlePath, pin));
            PinBox.Clear();
            DialogResult = true;
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
        {
            ErrorText.Text = exception.Message;
            PinBox.SelectAll();
            PinBox.Focus();
        }
        finally
        {
            pin = string.Empty;
            ImportButton.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void PinBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            Import_Click(ImportButton, new RoutedEventArgs());
            e.Handled = true;
        }
    }
}
