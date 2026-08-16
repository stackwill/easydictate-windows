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
            Text = "Easy Dictate",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        trayIcon.DoubleClick += (_, _) => ShowWindow();
        mainWindow.StatusChanged += (_, status) => ShowBalloon(status.Title, status.Message);

        if (!mainWindow.HasRequiredSecrets)
        {
            ShowWindow();
        }
    }

    private Forms.ContextMenuStrip BuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Easy Dictate", null, (_, _) => ShowWindow());
        menu.Items.Add("Check for updates", null, (_, _) => mainWindow?.CheckForUpdates());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        return menu;
    }

    private void ShowWindow()
    {
        mainWindow?.Show();
        mainWindow?.Activate();
    }

    private void ShowBalloon(string title, string message)
    {
        if (trayIcon is null)
        {
            return;
        }
        trayIcon.BalloonTipTitle = title;
        trayIcon.BalloonTipText = message;
        trayIcon.ShowBalloonTip(3000);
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
