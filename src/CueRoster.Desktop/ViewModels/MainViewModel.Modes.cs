using CueRoster.Application.Queries;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The two working modes: preparing (everything) and running the show (only
// what the operator needs). Running the show shows the program of the zone
// this computer plays, so the operator never looks at the wrong floor.
public sealed partial class MainViewModel
{
    private RelayCommand? _prepareModeCommand;
    private RelayCommand? _showModeCommand;

    /// <summary>Gets the command that switches to preparing, with the ribbon and every editing tool.</summary>
    public RelayCommand PrepareModeCommand => _prepareModeCommand ??= new RelayCommand(() =>
    {
        Mode.IsShowMode = false;
        return Task.CompletedTask;
    });

    /// <summary>Gets the command that switches to running the show.</summary>
    public RelayCommand ShowModeCommand => _showModeCommand ??= new RelayCommand(() => _context.RunAsync(EnterShowModeAsync));

    private async Task EnterShowModeAsync()
    {
        if (!HasEvent)
        {
            return;
        }

        IsBackstageOpen = false;
        CurrentPage = Page.Program;
        if ((await _context.Query(new GetPlaybackStatus()).ConfigureAwait(true)).Zone is { } zone)
        {
            Navigation.SelectZone(zone);
        }

        Mode.IsShowMode = true;
    }
}
