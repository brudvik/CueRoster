namespace CueRoster.Desktop.ViewModels;

// For running the show: the line GO starts next and the line playing, shown
// large above the program so the operator sees them from a step away.
public sealed partial class ProgramViewModel
{
    private ProgramLineViewModel? _nextLine;
    private ProgramLineViewModel? _currentLine;

    /// <summary>Gets the line GO starts next, or <see langword="null"/> when the program is done or empty.</summary>
    public ProgramLineViewModel? NextLine
    {
        get => _nextLine;
        private set
        {
            if (SetProperty(ref _nextLine, value))
            {
                OnPropertyChanged(nameof(HasNextLine));
            }
        }
    }

    /// <summary>Gets whether there is a next line to show.</summary>
    public bool HasNextLine => _nextLine is not null;

    /// <summary>Gets the line last started, or <see langword="null"/> before the first GO.</summary>
    public ProgramLineViewModel? CurrentLine
    {
        get => _currentLine;
        private set
        {
            if (SetProperty(ref _currentLine, value))
            {
                OnPropertyChanged(nameof(HasCurrentLine));
            }
        }
    }

    /// <summary>Gets whether a line has been started.</summary>
    public bool HasCurrentLine => _currentLine is not null;

    private void UpdateShowLines()
    {
        // A sequence that waits for GO is both current and next: show it as next.
        NextLine = Lines.FirstOrDefault(l => l.IsNext);
        CurrentLine = Lines.FirstOrDefault(l => l.IsCurrent && !l.IsNext);
    }
}
