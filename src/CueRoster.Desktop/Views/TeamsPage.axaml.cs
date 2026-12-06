using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// Shows teams, entries and tracks. Layout and bindings are in
/// <c>TeamsPage.axaml</c>; this file turns double-clicks into "edit" and
/// dropped music files into tracks.
/// </summary>
public sealed partial class TeamsPage : UserControl
{
    /// <summary>Creates the view.</summary>
    public TeamsPage() => InitializeComponent();

    private TeamsViewModel? ViewModel => DataContext as TeamsViewModel;

    private void OnTeamDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditTeamCommand?.TryExecute();

    private void OnEntryDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditEntryCommand?.TryExecute();

    private void OnTrackDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditTrackCommand?.TryExecute();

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

    /// <summary>The entry under the pointer, or the selected one when over its music column.</summary>
    private Domain.EntryId? DropTarget(DragEventArgs e)
    {
        if (AudioDrop.Target<EntryItem>(e) is { } item)
        {
            return item.View.Entry.Entry;
        }

        var overMusic = e.Source is Avalonia.Visual v && (TrackList.IsVisualAncestorOf(v) || NoTracksState.IsVisualAncestorOf(v) || v == TrackList);
        return overMusic ? ViewModel?.SelectedEntry?.View.Entry.Entry : null;
    }
}
