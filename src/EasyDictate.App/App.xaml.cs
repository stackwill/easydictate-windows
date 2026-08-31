using System.Windows;
using EasyDictate.Core;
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
        var paths = AppPaths.ForCurrentUser();
        app.DispatcherUnhandledException += (_, eventArgs) =>
        {
            var report = ClientError.Capture(paths, "Handling an unexpected application error", eventArgs.Exception);
            eventArgs.Handled = true;
            System.Windows.MessageBox.Show(
                $"{report.Heading}. {report.Message}\n\nReference: {report.Reference}\n\nThe app will now close safely. Reopen it and try once more.",
                "Les Joyeux Dictate needs attention",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            app.Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
        {
            if (eventArgs.ExceptionObject is Exception exception)
            {
                _ = ClientError.Capture(paths, "Handling a fatal application error", exception);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
        {
            _ = ClientError.Capture(paths, "Handling a background task error", eventArgs.Exception);
            eventArgs.SetObserved();
        };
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
