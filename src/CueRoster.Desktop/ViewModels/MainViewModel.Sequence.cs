using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The Sequence window, opened for the entry selected on the Teams page.
public sealed partial class MainViewModel
{
    private RelayCommand? _openSequenceCommand;

    /// <summary>Gets the Sequence window's content.</summary>
    public SequenceViewModel Sequence { get; }

    /// <summary>Gets the command that opens the Sequence window for the entry selected on the Teams page.</summary>
    public RelayCommand OpenSequenceCommand => _openSequenceCommand ??= new RelayCommand(OpenSequenceAsync, () => HasEvent);

    private async Task OpenSequenceAsync()
    {
        if (Sequence.UndoCommand is null)
        {
            Sequence.UseUndo(UndoCommand, RedoCommand);
        }

        if (Teams.SelectedEntry is { } entry)
        {
            await Sequence.ShowEntryAsync(entry.View.Entry.Entry).ConfigureAwait(true);
        }

        _context.Ui.ShowSequence(Sequence);
    }
}
