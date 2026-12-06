using Avalonia.Controls;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>The Sequence window. Layout is in <c>SequenceWindow.axaml</c>; one at a time.</summary>
public sealed partial class SequenceWindow : Window
{
    private static SequenceWindow? _open;

    /// <summary>Creates an empty window (needed by the XAML designer).</summary>
    public SequenceWindow() => InitializeComponent();

    /// <summary>Shows the window for <paramref name="sequence"/>, or brings the open one to the front.</summary>
    /// <param name="owner">The main window.</param>
    /// <param name="sequence">The Sequence page.</param>
    public static void Show(Window owner, SequenceViewModel sequence)
    {
        if (_open is { } open)
        {
            open.Activate();
            return;
        }

        _open = new SequenceWindow { DataContext = sequence };

        // A change still waiting is stored, and the preview stops, when the window closes.
        _open.Closed += async (_, _) =>
        {
            _open = null;
            await sequence.FlushAsync().ConfigureAwait(true);
        };
        _open.Show(owner);
    }
}
