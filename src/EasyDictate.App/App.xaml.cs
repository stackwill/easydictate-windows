using System.Windows;
using Forms = System.Windows.Forms;

namespace EasyDictate.App;

public partial class App : System.Windows.Application
{
    private MainWindow? mainWindow;
    private Forms.NotifyIcon? trayIcon;
    private bool isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        mainWindow = new MainWindow();
        mainWindow.Closing += (_, args) =>
        {
            if (isExiting)
            {
                return;
            }
            args.Cancel = true;
            mainWindow.Hide();
        };

        trayIcon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "Les Joyeux Dictate",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        trayIcon.DoubleClick += (_, _) => ShowWindow();

        if (!mainWindow.HasRequiredSecrets)
        {
            ShowWindow();
        }
    }

    private Forms.ContextMenuStrip BuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Les Joyeux Dictate", null, (_, _) => ShowWindow());
        menu.Items.Add("Check for updates", null, (_, _) => mainWindow?.CheckForUpdates());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        return menu;
    }

    private void ShowWindow()
    {
        mainWindow?.Show();
        mainWindow?.Activate();
    }

    private void ExitApplication()
    {
        isExiting = true;
        trayIcon?.Dispose();
        trayIcon = null;
        mainWindow?.Close();
        Shutdown();
    }
}
