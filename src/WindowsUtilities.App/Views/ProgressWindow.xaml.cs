using System.Windows;
using WindowsUtilities.App.Helpers;
using WindowsUtilities.App.ViewModels;

namespace WindowsUtilities.App.Views;

public partial class ProgressWindow : Window
{
    public ProgressWindow(ProgressViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        
        viewModel.RequestClose += () => {
            Application.Current.Dispatcher.Invoke(Close);
        };
    }
}
