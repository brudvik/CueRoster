using System.Windows.Input;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Undo and redo in the Sequence window: the event's own undo (every stored
// change of the sequence is one step), with a change still waiting to be
// stored stored first, so undo never skips the latest edit.
public sealed partial class SequenceViewModel
{
    /// <summary>Gets the command that undoes the latest change of the event.</summary>
    public RelayCommand UndoCommand { get; private set; } = null!;

    /// <summary>Gets the command that redoes the latest undone change.</summary>
    public RelayCommand RedoCommand { get; private set; } = null!;

    /// <summary>Uses the main window's undo and redo.</summary>
    /// <param name="undo">The event's undo.</param>
    /// <param name="redo">The event's redo.</param>
    public void UseUndo(ICommand undo, ICommand redo)
    {
        ArgumentNullException.ThrowIfNull(undo);
        ArgumentNullException.ThrowIfNull(redo);
        UndoCommand = new RelayCommand(() => RunAfterSaving(undo), () => undo.CanExecute(null) || _saveTimer.IsEnabled);
        RedoCommand = new RelayCommand(() => RunAfterSaving(redo), () => redo.CanExecute(null));
        undo.CanExecuteChanged += (_, _) => UndoCommand.RaiseCanExecuteChanged();
        redo.CanExecuteChanged += (_, _) => RedoCommand.RaiseCanExecuteChanged();
    }

    private async Task RunAfterSaving(ICommand command)
    {
        if (_saveTimer.IsEnabled)
        {
            await SaveAsync().ConfigureAwait(true);
        }

        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
