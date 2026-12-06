namespace CueRoster.Desktop.ViewModels;

/// <summary>The pages that can fill the middle of the window.</summary>
public enum Page
{
    /// <summary>The program (run order) of a zone.</summary>
    Program,

    /// <summary>Teams, entries and music.</summary>
    Teams,

    /// <summary>The change log.</summary>
    ChangeLog,

    /// <summary>The check before the show: problems to fix, such as music with silence.</summary>
    Check,
}
