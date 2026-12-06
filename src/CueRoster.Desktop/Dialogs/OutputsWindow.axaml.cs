using Avalonia.Controls;
using CueRoster.Desktop.ViewModels.Outputs;

namespace CueRoster.Desktop.Dialogs;

/// <summary>The show outputs window. Layout is in <c>OutputsWindow.axaml</c>; one at a time, beside the main window.</summary>
public sealed partial class OutputsWindow : Window
{
    private static OutputsWindow? _open;

    /// <summary>Creates an empty window (needed by the XAML designer).</summary>
    public OutputsWindow() => InitializeComponent();

    /// <summary>Shows the window, or brings the open one to the front.</summary>
    /// <param name="owner">The main window.</param>
    /// <param name="outputs">The window's content.</param>
    public static async void Show(Window owner, OutputsViewModel outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        if (_open is { } open)
        {
            open.Activate();
            return;
        }

        _open = new OutputsWindow { DataContext = outputs };
        _open.Closed += async (_, _) =>
        {
            _open = null;
            await outputs.CloseAsync().ConfigureAwait(true);
        };
        await outputs.LoadAsync().ConfigureAwait(true);
        outputs.StartSignalLog();
        _open.Show(owner);
    }
}
