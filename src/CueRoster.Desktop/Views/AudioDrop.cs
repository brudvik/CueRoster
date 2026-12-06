using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// Music files dragged from the file manager onto an entry. Shared by the
/// Teams and Program pages, so dropping works the same everywhere.
/// </summary>
internal static class AudioDrop
{
    // Formats CueRoster plays; anything else in a drop is ignored.
    private static readonly string[] Extensions = [".mp3", ".wav", ".flac", ".m4a", ".aac"];

    /// <summary>Gets the music files of a drag, as local paths; empty when it carries none.</summary>
    /// <param name="e">The drag.</param>
    /// <returns>The paths.</returns>
    public static IReadOnlyList<string> Paths(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles()?
            .Select(f => f.TryGetLocalPath())
            .OfType<string>()
            .Where(p => Extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
            .ToList() ?? [];

    /// <summary>Shows the copy cursor over a target only when the drag carries music.</summary>
    /// <param name="e">The drag.</param>
    /// <param name="hasTarget">Whether the pointer is over something that takes music.</param>
    public static void ShowEffect(DragEventArgs e, bool hasTarget)
    {
        e.DragEffects = hasTarget && Paths(e).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>Finds the data of the row under the pointer, such as an entry line.</summary>
    /// <typeparam name="T">The kind of row.</typeparam>
    /// <param name="e">The drag.</param>
    /// <returns>The row's data, or <see langword="null"/>.</returns>
    public static T? Target<T>(DragEventArgs e)
        where T : class =>
        (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<T>().FirstOrDefault();

    /// <summary>Adds the dropped music to an entry, through the Teams page so it is checked as when picked.</summary>
    /// <param name="from">A control in the main window.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="paths">The files.</param>
    /// <returns>A task that completes when the music is added.</returns>
    public static Task AddAsync(Control from, Domain.EntryId entry, IReadOnlyList<string> paths) =>
        TopLevel.GetTopLevel(from)?.DataContext is MainViewModel main && paths.Count > 0
            ? main.Teams.AddMusicAsync(entry, paths)
            : Task.CompletedTask;
}
