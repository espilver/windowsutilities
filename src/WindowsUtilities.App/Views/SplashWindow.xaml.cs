using System.Windows;

namespace WindowsUtilities.App.Views;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
    }

    public void SetProgress(double value, string status)
    {
        var animation = new System.Windows.Media.Animation.DoubleAnimation(value, System.TimeSpan.FromMilliseconds(400))
        {
            EasingFunction = new System.Windows.Media.Animation.CircleEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        progressBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, animation);
        statusText.Text = status;
    }
}
