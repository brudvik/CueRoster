using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// "Add music …" on a program line or listed entry that has none, so a gap
// seen in the program can be fixed where it is seen.
public sealed partial class ProgramViewModel
{
    private RelayCommand? _addMusic;

    /// <summary>Gets or sets what adds music to an entry (the Teams page does it, so it is checked the same way).</summary>
    public Func<EntryId, Task>? AddMusic { get; set; }

    /// <summary>Gets the command that adds music to the entry given as its parameter.</summary>
    public RelayCommand AddMusicCommand => _addMusic ??= new RelayCommand(
        parameter => parameter is EntryId entry && AddMusic is { } add ? add(entry) : Task.CompletedTask);
}
