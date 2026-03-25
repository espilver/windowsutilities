using System.Threading.Tasks;
using System.Windows;
using WindowsUtilities.App.Helpers;
using WindowsUtilities.App.Views;

namespace WindowsUtilities.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Show splash screen
        var splash = new SplashWindow();
        splash.Show();

        this.DispatcherUnhandledException += (s, args) =>
        {
            System.IO.File.WriteAllText("crash.txt", args.Exception.ToString());
            args.Handled = true;
            Current.Shutdown();
        };

        // Initialize background services and settings
        await Task.Run(async () => {
            // Step 1: Settings
            Dispatcher.Invoke(() => splash.SetProgress(20, "Cargando configuración..."));
            await Task.Delay(400);
            
            // Step 2: Theme
            Dispatcher.Invoke(() => {
                splash.SetProgress(50, "Aplicando temas...");
                ThemeManager.ApplyAll();
            });
            await Task.Delay(400);
            
            // Step 3: Initialization
            Dispatcher.Invoke(() => splash.SetProgress(80, "Iniciando componentes..."));
            await Task.Delay(400);

            // Step 4: Ready
            Dispatcher.Invoke(() => splash.SetProgress(100, "Listo."));
            await Task.Delay(300);
        });

        // Show main window
        var main = new MainWindow();
        this.MainWindow = main;
        main.Show();
        
        splash.Close();
    }
}
