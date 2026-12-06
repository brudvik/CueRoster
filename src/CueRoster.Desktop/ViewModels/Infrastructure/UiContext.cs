using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Desktop.Localization;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// What every view model needs: the dispatcher to send commands, dialogs to
/// ask the user, and one place that turns errors into readable messages.
/// </summary>
/// <param name="dispatcher">Sends commands and queries.</param>
/// <param name="ui">Shows dialogs.</param>
public sealed class UiContext(IDispatcher dispatcher, IUserInteraction ui)
{
    /// <summary>Gets the dispatcher.</summary>
    public IDispatcher Dispatcher { get; } = dispatcher;

    /// <summary>Gets the dialogs.</summary>
    public IUserInteraction Ui { get; } = ui;

    /// <summary>Gets how much of the interface this computer shows, shared by every page.</summary>
    public InterfaceMode Mode { get; } = new();

    /// <summary>Sends a command.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="command">The command.</param>
    /// <returns>The result.</returns>
    public Task<T> Send<T>(ICommand<T> command) => Dispatcher.SendAsync(command);

    /// <summary>Runs a query.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="query">The query.</param>
    /// <returns>The result.</returns>
    public Task<T> Query<T>(IQuery<T> query) => Dispatcher.QueryAsync(query);

    /// <summary>
    /// Runs a user action and shows any expected error (a broken rule, an
    /// unreadable file, missing music) as a translated message instead of
    /// crashing. Unexpected errors still crash, so bugs are not hidden.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns><see langword="true"/> when the action completed.</returns>
    public async Task<bool> RunAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        string? message;
        try
        {
            await action().ConfigureAwait(true);
            return true;
        }
        catch (DomainException ex)
        {
            message = Localizer.Get($"Error_{ex.Code}");
        }
        catch (AudioException ex)
        {
            message = Localizer.Format("Error_Audio", ex.Message);
        }
        catch (EventDocumentException ex)
        {
            message = Localizer.Format("Error_Document", ex.Message);
        }
        catch (Application.Import.EntrySheetException ex)
        {
            message = $"{Localizer.Get("Error_EntrySheet")}{Environment.NewLine}{Environment.NewLine}{ex.Message}";
        }
        catch (NoEventOpenException)
        {
            message = Localizer.Get("Error_NoEvent");
        }
        catch (IOException ex)
        {
            message = Localizer.Format("Error_File", ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            message = Localizer.Format("Error_File", ex.Message);
        }

        await Ui.ShowMessageAsync(Localizer.Get("Error_Title"), message).ConfigureAwait(true);
        return false;
    }
}
