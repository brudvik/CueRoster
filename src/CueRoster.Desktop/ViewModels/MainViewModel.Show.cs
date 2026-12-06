using CueRoster.Application.Auditing;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Show-day safety: the setup lock, and undo and redo.
public sealed partial class MainViewModel
{
    private UndoState _undo = new(null, null);

    /// <summary>Gets whether the setup is locked for the show.</summary>
    public bool IsSetupLocked => _document.IsSetupLocked;

    /// <summary>Gets the command that locks the setup, or unlocks it after asking.</summary>
    public RelayCommand ToggleLockCommand { get; private set; } = null!;

    /// <summary>Gets the command that undoes the last change.</summary>
    public RelayCommand UndoCommand { get; private set; } = null!;

    /// <summary>Gets the command that redoes the last undone change.</summary>
    public RelayCommand RedoCommand { get; private set; } = null!;

    /// <summary>Gets the tooltip of the undo button, naming what it undoes.</summary>
    public string UndoTip => Tip("Cmd_Undo", _undo.UndoAction);

    /// <summary>Gets the tooltip of the redo button, naming what it redoes.</summary>
    public string RedoTip => Tip("Cmd_Redo", _undo.RedoAction);

    private void CreateShowCommands()
    {
        ToggleLockCommand = DocumentCommand(ToggleLockAsync, () => HasEvent);
        UndoCommand = DocumentCommand(() => _context.Send(new Undo()), () => _undo.UndoAction is not null);
        RedoCommand = DocumentCommand(() => _context.Send(new Redo()), () => _undo.RedoAction is not null);
    }

    private async Task RefreshUndoStateAsync()
    {
        _undo = await _context.Query(new GetUndoState()).ConfigureAwait(true);
        OnPropertyChanged(nameof(UndoTip));
        OnPropertyChanged(nameof(RedoTip));
    }

    /// <summary>
    /// Locking is one click; unlocking asks first, because on the day it is
    /// what lets a volunteer change teams and music by mistake.
    /// </summary>
    private async Task ToggleLockAsync()
    {
        if (!IsSetupLocked)
        {
            await _context.Send(new LockSetup()).ConfigureAwait(true);
            return;
        }

        if (await _context.Ui.ConfirmAsync(Localizer.Get("Cmd_Unlock"), Localizer.Get("Confirm_Unlock"), allowCancel: false)
                .ConfigureAwait(true) == DialogChoice.Yes)
        {
            await _context.Send(new UnlockSetup()).ConfigureAwait(true);
        }
    }

    private static string Tip(string key, string? action)
    {
        if (action is null)
        {
            return Localizer.Get(key);
        }

        // A command from a newer version may have no translation: show its name.
        var name = Localizer.Get("Action_" + action);
        return $"{Localizer.Get(key)}: {(name.StartsWith('[') ? action : name)}";
    }
}
