using System.Windows;
using WindowsUtilities.App.Helpers;

namespace WindowsUtilities.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Apply Windows 11 Mica backdrop and dark/light mode
        var isDark = UserSettings.Instance.EffectiveTheme == "dark";
        MicaHelper.Apply(this, isDark);

        if (DataContext is ViewModels.MainViewModel viewModel)
        {
            viewModel.PropertyChanged += (s, ev) =>
            {
                if (ev.PropertyName == nameof(ViewModels.MainViewModel.IsCompactMode))
                {
                    UpdateSidebarState(viewModel.IsCompactMode);
                }
            };
            
            // Initial state
            UpdateSidebarState(viewModel.IsCompactMode);
        }
    }

    private void UpdateSidebarState(bool isCompact)
    {
        VisualStateManager.GoToElementState(rootGrid, isCompact ? "Compact" : "Wide", true);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DataContext is ViewModels.MainViewModel viewModel)
        {
            bool isCompact = e.NewSize.Width < 850;
            if (viewModel.IsCompactMode != isCompact)
            {
                viewModel.IsCompactMode = isCompact;
            }
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (UserSettings.Instance.BackgroundScan)
        {
            e.Cancel = true;
            this.Hide();
            MyNotifyIcon.ShowBalloonTip("Windows Utilities", 
                "La aplicación sigue funcionando en segundo plano.", 
                Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
        }
        else
        {
            base.OnClosing(e);
        }
    }

    public void OpenMenuItem_Click(object sender, RoutedEventArgs e)
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
    }

    public void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        MyNotifyIcon.Dispose();
        Application.Current.Shutdown();
    }
}