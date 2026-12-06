using CueRoster.Application.Display;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Hall screens: opening one, and sharing this computer's on the network.
public sealed partial class MainViewModel
{
    private ILiveStatusChannel _liveStatus = null!;
    private LiveStatusSharer? _sharer;

    /// <summary>
    /// Gets the command that opens a hall screen. It works without an open
    /// event too: a computer at the entrance can follow a zone run elsewhere.
    /// </summary>
    public RelayCommand OpenHallScreenCommand { get; private set; } = null!;

    private void InitializeScreens(ILiveStatusChannel liveStatus)
    {
        _liveStatus = liveStatus;
        _sharer = new LiveStatusSharer(_context, liveStatus, () => Settings.ShareLiveStatus);
        OpenHallScreenCommand = new RelayCommand(() =>
        {
            _context.Ui.OpenHallScreen(new HallScreenViewModel(_context, _liveStatus));
            return Task.CompletedTask;
        });
    }
}
