using System.Windows.Input;

namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// A button command that runs an asynchronous action. While it runs the
/// command is disabled, so a double click cannot start it twice (important
/// for GO).
/// </summary>
/// <remarks>
/// Errors are not handled here: actions are wrapped by
/// <see cref="UiContext.RunAsync"/>, which shows them to the user.
/// </remarks>
public sealed class RelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _running;

    /// <summary>Creates a command.</summary>
    /// <param name="execute">What the command does.</param>
    /// <param name="canExecute">When the command is available; always when omitted.</param>
    public RelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute)
    {
    }

    /// <summary>Creates a command that receives the control's parameter, such as the clicked place in a waveform.</summary>
    /// <param name="execute">What the command does with the parameter.</param>
    /// <param name="canExecute">When the command is available; always when omitted.</param>
    public RelayCommand(Func<object?, Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    /// <inheritdoc />
    public async void Execute(object? parameter)
    {
        // async void is how ICommand works; the action itself never throws,
        // because UiContext.RunAsync catches and shows every error.
        if (!CanExecute(parameter))
        {
            return;
        }

        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter).ConfigureAwait(true);
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>Runs the command if it is available; used for keys and double-clicks.</summary>
    public void TryExecute()
    {
        if (CanExecute(null))
        {
            Execute(null);
        }
    }

    /// <summary>Tells buttons to ask <see cref="CanExecute"/> again.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
