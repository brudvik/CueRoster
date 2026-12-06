using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

/// <summary>Another entry whose sequence can be copied.</summary>
/// <param name="Label">The team and the entry, such as "Fjordbyen – Show".</param>
/// <param name="Entry">The entry.</param>
public sealed record CopySource(string Label, EntryView Entry);

// Starting from what exists: another entry's sequence, or a template kept on
// this computer. Timing goes by track position; cue points and beats only
// come along when the track is the same music file.
public sealed partial class SequenceViewModel
{
    private IReadOnlyList<CopySource> _copySources = [];

    /// <summary>Gets the other entries with a sequence.</summary>
    public IReadOnlyList<CopySource> CopySources
    {
        get => _copySources;
        private set => SetProperty(ref _copySources, value);
    }

    /// <summary>Gets or sets the entry to copy from; choosing one copies at once.</summary>
    public CopySource? SelectedCopySource
    {
        get => null;
        set
        {
            if (value is not null)
            {
                Apply(CopyOf(value.Entry));
                Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(SelectedCopySource)));   // the box shows its prompt again
            }
        }
    }

    /// <summary>Gets this computer's templates.</summary>
    public ObservableCollection<SequenceTemplate> Templates { get; } = [];

    /// <summary>Gets or sets the template to use; choosing one applies it at once.</summary>
    public SequenceTemplate? SelectedTemplate
    {
        get => null;
        set
        {
            if (value is not null && _entry is { } entry)
            {
                var tracks = entry.Tracks.Select(t => t.Track).ToList();
                var cues = Build().CuePoints;   // the template has no cue points: keep the entry's own
                Apply(value.ToSequence(tracks) with { CuePoints = cues, Beats = _beats });
                Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(SelectedTemplate)));
            }
        }
    }

    /// <summary>Gets the command that keeps this sequence's timing as a template.</summary>
    public RelayCommand SaveTemplateCommand { get; private set; } = null!;

    /// <summary>Gets the command that removes a template (the parameter).</summary>
    public RelayCommand RemoveTemplateCommand { get; private set; } = null!;

    private void InitializeCopyCommands()
    {
        SaveTemplateCommand = new RelayCommand(SaveTemplateAsync, () => HasEntry);
        RemoveTemplateCommand = new RelayCommand(async p =>
        {
            if (p is SequenceTemplate template)
            {
                await Context.RunAsync(() => Context.Send(new RemoveSequenceTemplate(template.Name))).ConfigureAwait(true);
                await LoadTemplatesAsync().ConfigureAwait(true);
            }
        });
    }

    private void FillCopySources(IReadOnlyList<TeamView> teams) =>
        CopySources = [.. teams.SelectMany(t => t.Entries.Select(e => new CopySource($"{t.Name} – {e.Entry.Title}", e.Entry)))
            .Where(s => s.Entry.Sequence is not null && s.Entry.Entry != _entryId)];

    private async Task LoadTemplatesAsync()
    {
        var templates = await Context.Query(new GetSequenceTemplates()).ConfigureAwait(true);
        Templates.Clear();
        foreach (var template in templates)
        {
            Templates.Add(template);
        }
    }

    /// <summary>Another entry's sequence moved onto this entry's tracks, position by position.</summary>
    private EntrySequence CopyOf(EntryView source)
    {
        var from = source.Sequence!;
        var tracks = _entry?.Tracks ?? [];
        var transitions = new List<TrackTransition>();
        var cues = new List<CuePoint>();
        var beats = new List<BeatGrid>();
        for (var i = 0; i < tracks.Count && i < source.Tracks.Count; i++)
        {
            var (theirs, ours) = (source.Tracks[i], tracks[i]);
            if (i > 0 && from.Transitions.FirstOrDefault(t => t.Track == theirs.Track) is { } transition)
            {
                transitions.Add(transition with { Track = ours.Track });
            }

            if (theirs.ContentHash == ours.ContentHash)
            {
                cues.AddRange(from.CuePointsOf(theirs.Track).Select(c => c with { Id = Guid.NewGuid(), Track = ours.Track }));
                if (from.BeatsOf(theirs.Track) is { } grid)
                {
                    beats.Add(grid with { Track = ours.Track });
                }
            }
        }

        return new EntrySequence(from.StartDelay, transitions, from.FadeOut, cues) { FadeIn = from.FadeIn, Curve = from.Curve, Beats = beats };
    }

    private void Apply(EntrySequence sequence)
    {
        Fill(sequence);
        UpdateLayout();
        RaiseBeats();
        OnPropertyChanged(nameof(Summary));
        Changed();
    }

    private async Task SaveTemplateAsync()
    {
        if (_entry is not { } entry)
        {
            return;
        }

        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Sequence_SaveTemplate"), new InputField(Localizer.Get("Field_Title"), entry.Title)).ConfigureAwait(true);
        if (values is [{ Length: > 0 } name])
        {
            var template = SequenceTemplate.From(name, Build(), [.. entry.Tracks.Select(t => t.Track)]);
            await Context.RunAsync(() => Context.Send(new SaveSequenceTemplate(template))).ConfigureAwait(true);
            await LoadTemplatesAsync().ConfigureAwait(true);
        }
    }
}
