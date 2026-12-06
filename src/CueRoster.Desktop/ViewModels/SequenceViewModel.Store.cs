using System.Text.Json;
using CueRoster.Application.Teams;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

// Filling the fields from the stored sequence, and storing what they describe.
public sealed partial class SequenceViewModel
{
    private List<BeatGrid> _beats = [];
    private decimal _fadeIn;
    private int _curveIndex;

    /// <summary>Gets or sets the fade in at the start of the first track, in seconds; zero for none.</summary>
    public decimal FadeIn
    {
        get => _fadeIn;
        set => Set(ref _fadeIn, Math.Clamp(value, 0, (decimal)EntrySequence.MaxFadeIn.TotalSeconds));
    }

    /// <summary>Gets or sets the fades' shape as a list position: 0 linear, 1 equal power.</summary>
    public int CurveIndex
    {
        get => _curveIndex;
        set
        {
            if (Enum.IsDefined((FadeCurve)value) && SetProperty(ref _curveIndex, value))
            {
                Changed();
            }
        }
    }

    private void Fill(EntrySequence? stored)
    {
        _loading = true;
        var sequence = stored ?? EntrySequence.Straight;
        IsSequence = stored is not null;
        StartDelay = (decimal)sequence.StartDelay.TotalSeconds;
        FadeOut = (decimal)(sequence.FadeOut?.TotalSeconds ?? 0);
        FadeIn = (decimal)(sequence.FadeIn?.TotalSeconds ?? 0);
        CurveIndex = (int)sequence.Curve;
        _beats = [.. sequence.Beats];
        Transitions.Clear();
        var tracks = _entry?.Tracks ?? [];
        for (var i = 1; i < tracks.Count; i++)
        {
            var transition = sequence.TransitionInto(tracks[i].Track);
            Transitions.Add(new TransitionRow(tracks[i].Track, $"{i + 1}. {tracks[i].Title}", transition, Changed));
        }

        FillCues(sequence);
        _loading = false;
    }

    /// <summary>The sequence as the fields describe it.</summary>
    private EntrySequence Build() => new(
        TimeSpan.FromSeconds((double)StartDelay),
        [.. Transitions.Where(t => t.IsSet).Select(t => t.ToTransition())],
        FadeOut > 0 ? TimeSpan.FromSeconds((double)FadeOut) : null,
        [.. Cues.Select(c => c.ToCuePoint())])
    {
        FadeIn = FadeIn > 0 ? TimeSpan.FromSeconds((double)FadeIn) : null,
        Curve = (FadeCurve)CurveIndex,
        Beats = _beats,
    };

    private async Task SaveAsync()
    {
        _saveTimer.Stop();
        if (_entryId is not { } entry || _entry is null)
        {
            return;
        }

        var sequence = _isSequence ? Build() : null;
        if (!await Context.RunAsync(() => Context.Send(new SetSequence(entry, sequence))).ConfigureAwait(true))
        {
            await LoadAsync(rebuild: true).ConfigureAwait(true);   // refused (such as a locked setup): show what is stored
        }
    }

    /// <summary>A text that is equal for equal sequences (records with lists compare lists by reference).</summary>
    private static string Key(EntrySequence? s) => s is null ? "-" : JsonSerializer.Serialize(s);
}
