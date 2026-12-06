using Avalonia.Controls;

namespace CueRoster.Desktop.Views;

/// <summary>Shows the playback panel (zone, now playing, GO, favorites). Layout and bindings are in <c>PlaybackPanel.axaml</c>.</summary>
public sealed partial class PlaybackPanel : UserControl
{
    /// <summary>Creates the view.</summary>
    public PlaybackPanel() => InitializeComponent();
}
