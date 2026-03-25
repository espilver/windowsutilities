using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using WindowsUtilities.App.Commands;

namespace WindowsUtilities.App.ViewModels;

public enum StepStatus { Pending, InProgress, Completed, Failed }

public class ProgressStep : ViewModelBase
{
    private StepStatus _status = StepStatus.Pending;
    private string _description = string.Empty;

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public StepStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}

public class ProgressViewModel : ViewModelBase
{
    private string _title = "Task Progress";
    private string _statusText = "Initializing...";
    private double _progressValue;
    private string _consoleOutput = string.Empty;
    private bool _isFinished;
    private bool _success = true;

    public ProgressViewModel()
    {
        CloseCommand = new RelayCommand(OnClose, () => IsFinished);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => SetProperty(ref _progressValue, value);
    }

    public string ConsoleOutput
    {
        get => _consoleOutput;
        set => SetProperty(ref _consoleOutput, value);
    }

    public bool IsFinished
    {
        get => _isFinished;
        set
        {
            if (SetProperty(ref _isFinished, value))
            {
                (CloseCommand as RelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public bool Success
    {
        get => _success;
        set => SetProperty(ref _success, value);
    }

    public ObservableCollection<ProgressStep> Steps { get; } = new();

    public ICommand CloseCommand { get; }

    public event Action? RequestClose;

    private void OnClose()
    {
        RequestClose?.Invoke();
    }

    public void AddStep(string description)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            Steps.Add(new ProgressStep { Description = description });
        });
    }

    public void UpdateStep(int index, bool? isCompleted)
    {
        SetStepStatus(index, isCompleted == true ? StepStatus.Completed : isCompleted == false ? StepStatus.Failed : StepStatus.InProgress);
    }

    public void SetStepStatus(int index, StepStatus status)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (index >= 0 && index < Steps.Count)
            {
                Steps[index].Status = status;
            }
        });
    }

    public void AppendLog(string text)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            ConsoleOutput += text + Environment.NewLine;
        });
    }
}
