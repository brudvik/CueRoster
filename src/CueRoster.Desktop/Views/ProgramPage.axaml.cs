using Avalonia.Controls;
using Avalonia.Input;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// Shows a zone's program. Layout and bindings are in <c>ProgramPage.axaml</c>;
/// this file turns double-clicks into commands and dropped music files into tracks.
/// </summary>
public sealed partial class ProgramPage : UserControl
{
    /// <summary>Creates the view.</summary>
    public ProgramPage() => InitializeComponent();

    private ProgramViewModel? ViewModel => DataContext as ProgramViewModel;

    /// <summary>Double-clicking a line makes it the next for GO.</summary>
    private void OnLineDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.CueCommand?.TryExecute();

    /// <summary>Double-clicking an unscheduled entry adds it to the program.</summary>
    private void OnUnscheduledDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.ScheduleCommand?.TryExecute();

    private void OnDragOver(object? sender, DragEventArgs e) => AudioDrop.ShowEffect(e, DropTarget(e) is not null);

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        // async void: an event handler; AddAsync shows its own errors.
        if (DropTarget(e) is { } entry)
        {
            e.Handled = true;
            await AudioDrop.AddAsync(this, entry, AudioDrop.Paths(e)).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// The entry of the line under the pointer, in the program or in the list
    /// of entries not in one. None while running the show, which never edits.
    /// </summary>
    private Domain.EntryId? DropTarget(DragEventArgs e) =>
        ViewModel?.Mode.IsShowMode == true
            ? null
            : AudioDrop.Target<ProgramLineViewModel>(e)?.Entry ?? AudioDrop.Target<UnscheduledEntry>(e)?.Entry;
}
