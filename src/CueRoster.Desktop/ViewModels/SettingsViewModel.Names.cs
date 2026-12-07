using CueRoster.Application.Settings;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The names this computer remembers for suggestions. They can hold children's
// names (soloists), so a computer lent out or shared can be wiped clean here.
public sealed partial class SettingsViewModel
{
    private RelayCommand? _forgetNames;

    /// <summary>Gets the command that forgets every remembered team, club, hall and class name.</summary>
    public RelayCommand ForgetNamesCommand => _forgetNames ??= Command(ForgetNamesAsync);

    private async Task ForgetNamesAsync()
    {
        await Context.Send(new ForgetRememberedNames()).ConfigureAwait(true);
        await Context.Ui.ShowMessageAsync(Localizer.Get("Settings_ForgetNames"), Localizer.Get("Settings_NamesForgotten"))
            .ConfigureAwait(true);
    }
}
