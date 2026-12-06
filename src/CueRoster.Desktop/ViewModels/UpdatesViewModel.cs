using Avalonia.Threading;
using CueRoster.Application.Updates;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// New versions: looks a minute after start and then once a day (unless
/// turned off), downloads in the background, and offers a restart in the
/// status bar. Never a dialog by itself and never a restart by itself: an
/// update must not interrupt a show.
/// </summary>
public sealed class UpdatesViewModel : ViewModelBase, IDisposable
{
    private static readonly TimeSpan FirstLook = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Daily = TimeSpan.FromDays(1);

    private readonly UiContext _context;
    private readonly DispatcherTimer _timer;
    private UpdateCheck? _last;
    private bool _isChecking;

    /// <summary>Creates the section and starts the timer for the first look.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public UpdatesViewModel(UiContext context)
    {
        _context = context;
        _timer = new DispatcherTimer(FirstLook, DispatcherPriority.Background, async (_, _) => await LookAsync(automatic: true).ConfigureAwait(true));
        _timer.Start();
        CheckNowCommand = new RelayCommand(() => LookAsync(automatic: false), () => !_isChecking);
        RestartCommand = new RelayCommand(RestartAsync, () => IsReady);
    }

    /// <summary>Raised when the operator chose to restart into the new version: the window should close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets whether a new version is downloaded and waits for a restart.</summary>
    public bool IsReady => _last?.State == UpdateState.Ready;

    /// <summary>Gets whether the window should restart into the new version once it closes.</summary>
    public bool RestartOnClose { get; private set; }

    /// <summary>Gets the status bar's offer, such as "Version 0.2.0 is ready – restart".</summary>
    public string ReadyText => IsReady ? Localizer.Format("Update_Ready", _last!.Version ?? string.Empty) : string.Empty;

    /// <summary>Gets what the last look found, for the settings.</summary>
    public string StatusText => _isChecking ? Localizer.Get("Update_Checking") : _last?.State switch
    {
        UpdateState.NotInstalled => Localizer.Get("Update_NotInstalled"),
        UpdateState.UpToDate => Localizer.Get("Update_UpToDate"),
        UpdateState.Ready => ReadyText,
        UpdateState.Failed => Localizer.Get("Update_Failed"),
        _ => string.Empty,
    };

    /// <summary>Gets the command that looks for a new version now.</summary>
    public RelayCommand CheckNowCommand { get; }

    /// <summary>Gets the command that closes CueRoster and starts the new version.</summary>
    public RelayCommand RestartCommand { get; }

    /// <summary>Stops the timer.</summary>
    public void Dispose() => _timer.Stop();

    /// <summary>Called when the window really closes: hands over to the updater if a restart was chosen.</summary>
    /// <returns>A task that completes when handed over.</returns>
    public Task OnClosingAsync() =>
        RestartOnClose ? _context.RunAsync(() => _context.Send(new ApplyUpdateOnExit())) : Task.CompletedTask;

    private async Task LookAsync(bool automatic)
    {
        _timer.Interval = Daily;
        if (_isChecking || (automatic && IsReady))
        {
            return;
        }

        _isChecking = true;
        Raise();
        try
        {
            _last = await _context.Send(new CheckForUpdates(automatic)).ConfigureAwait(true);
        }
        finally
        {
            _isChecking = false;
            Raise();
        }
    }

    private async Task RestartAsync()
    {
        var choice = await _context.Ui.ConfirmAsync(
            Localizer.Get("Update_Title"), Localizer.Format("Update_RestartConfirm", _last?.Version ?? string.Empty), allowCancel: false).ConfigureAwait(true);
        if (choice == DialogChoice.Yes)
        {
            RestartOnClose = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Raise()
    {
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(ReadyText));
        OnPropertyChanged(nameof(StatusText));
        CheckNowCommand.RaiseCanExecuteChanged();
        RestartCommand.RaiseCanExecuteChanged();
    }
}
