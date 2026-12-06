using Avalonia.Controls;

namespace CueRoster.Desktop.Views;

/// <summary>
/// The Prepare / Run the show switch in the window frame. Layout and
/// bindings are in <c>ModeSwitch.axaml</c>; there is no logic here.
/// </summary>
public sealed partial class ModeSwitch : UserControl
{
    /// <summary>Creates the switch.</summary>
    public ModeSwitch() => InitializeComponent();
}
