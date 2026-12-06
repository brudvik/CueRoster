using Avalonia.Controls;

namespace CueRoster.Desktop.Views;

/// <summary>Shows the ribbon (File button, tabs and the selected tab's groups). Layout and bindings are in <c>RibbonView.axaml</c>.</summary>
public sealed partial class RibbonView : UserControl
{
    /// <summary>Creates the view.</summary>
    public RibbonView() => InitializeComponent();
}
