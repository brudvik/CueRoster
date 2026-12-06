using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Desktop.ViewModels.Outputs;

namespace CueRoster.Desktop.ViewModels;

// The show outputs window: where this computer sends its show signals.
public sealed partial class MainViewModel
{
    private RelayCommand? _openOutputsCommand;

    /// <summary>Gets the show outputs window's content.</summary>
    public OutputsViewModel Outputs { get; }

    /// <summary>Gets the command that opens the show outputs window (set up per computer, so no event is needed).</summary>
    public RelayCommand OpenOutputsCommand => _openOutputsCommand ??= new RelayCommand(() =>
    {
        _context.Ui.ShowOutputs(Outputs);
        return Task.CompletedTask;
    });
}
