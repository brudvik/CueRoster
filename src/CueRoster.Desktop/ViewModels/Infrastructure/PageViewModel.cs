namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// Base for the parts of the window that show the open event. The main view
/// model calls <see cref="RefreshAsync"/> after every change, so each part
/// reads fresh data through queries instead of tracking changes itself.
/// </summary>
/// <param name="context">Dispatcher and dialogs.</param>
public abstract class PageViewModel(UiContext context) : ViewModelBase
{
    /// <summary>Gets the dispatcher and dialogs.</summary>
    protected UiContext Context { get; } = context;

    /// <summary>Gets how much of the interface is shown, for views that hide advanced parts.</summary>
    public InterfaceMode Mode => Context.Mode;

    /// <summary>Reloads the data shown, keeping the selection where possible.</summary>
    /// <param name="hasEvent">Whether an event is open; when not, the page clears itself.</param>
    /// <returns>A task that completes when the data is loaded.</returns>
    public abstract Task RefreshAsync(bool hasEvent);

    /// <summary>Creates a command whose action shows errors instead of throwing.</summary>
    /// <param name="action">The action.</param>
    /// <param name="canExecute">When the command is available.</param>
    /// <returns>The command.</returns>
    protected RelayCommand Command(Func<Task> action, Func<bool>? canExecute = null) =>
        new(() => Context.RunAsync(action), canExecute);
}
