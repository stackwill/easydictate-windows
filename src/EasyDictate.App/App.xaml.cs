using System.Windows;
using Velopack;

namespace EasyDictate.App;

public partial class App : System.Windows.Application
{
    [STAThread]
    private static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        UpdateService.ApplyPendingUpdateBeforeStartup();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();

        mainWindow.CheckForUpdatesSilently();
    }
}
