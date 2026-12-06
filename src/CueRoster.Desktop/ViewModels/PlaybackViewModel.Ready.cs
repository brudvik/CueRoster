using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels;

/// <summary>What the card shows while nothing plays.</summary>
public enum ReadyState
{
    /// <summary>The next team can go on: GO starts it.</summary>
    NextTeam,

    /// <summary>The team is not done: GO starts its next track, which does not follow on by itself.</summary>
    Continuing,

    /// <summary>The zone's program has no lines, so GO has nothing to play.</summary>
    EmptyProgram,

    /// <summary>Everything in the program has been played.</summary>
    Ended,
}

// The card shown while nothing plays and what GO starts next. A first-time
// operator reads the card, not the small text under GO, so it must say when
// a team is still on the floor (an entry whose tracks each need a GO) and
// when there is nothing to play at all.
public sealed partial class PlaybackViewModel
{
    private ReadyState _readyState = ReadyState.NextTeam;
    private string _continueTeam = string.Empty;
    private string _continueTrack = string.Empty;
    private bool _hasNext;

    // Set when the panel is refreshed, so the card is worked out even if the
    // next cue is the same as before (such as "none" in a new event).
    private bool _describeDue = true;

    /// <summary>Gets what the card shows while nothing plays.</summary>
    public ReadyState ReadyState => _readyState;

    /// <summary>Gets whether the team on the floor still has tracks to play, so the card warns.</summary>
    public bool IsContinuing => _readyState == ReadyState.Continuing;

    /// <summary>Gets the card's heading, such as "Ready for the next team" or "Northern Lights is not done".</summary>
    public string ReadyTitle => _readyState switch
    {
        ReadyState.Continuing => Localizer.Format("Playback_ContinueTitle", _continueTeam),
        ReadyState.EmptyProgram => Localizer.Get("Playback_EmptyTitle"),
        ReadyState.Ended => Localizer.Get("Playback_EndedTitle"),
        _ => Localizer.Get("Playback_ReadyTitle"),
    };

    /// <summary>Gets the card's text: what GO does now.</summary>
    public string ReadyText => _readyState switch
    {
        ReadyState.Continuing => Localizer.Format("Playback_ContinueText", _continueTrack),
        ReadyState.EmptyProgram => Localizer.Get("Playback_EmptyText"),
        ReadyState.Ended => Localizer.Get("Playback_EndedText"),
        _ => Localizer.Get("Playback_ReadyText"),
    };

    /// <summary>Works out the text under GO and the ready card for the next cue.</summary>
    /// <param name="status">The player's status.</param>
    /// <returns>What GO starts, for the text under the button.</returns>
    private async Task<string> DescribeNextAsync(PlaybackStatus status)
    {
        _describeDue = false;
        if (status.Zone is not { } zone)
        {
            SetReady(ReadyState.NextTeam, hasNext: false);
            return string.Empty;
        }

        var view = await Context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        if (status.NextItem is not { } next)
        {
            SetReady(view.Lines.Count == 0 ? ReadyState.EmptyProgram : ReadyState.Ended, hasNext: false);
            return view.Lines.Count == 0 ? string.Empty : Localizer.Get("Playback_NoNext");
        }

        var line = view.Lines.FirstOrDefault(l => l.Item == next);
        if (line?.Entry is not { } entry)
        {
            SetReady(ReadyState.NextTeam, hasNext: true);
            return line?.BreakLabel ?? string.Empty;
        }

        // GO's place is a later track of the line last started: the team is
        // still performing, unless a sequence plays its tracks on by itself.
        var text = $"{entry.TeamName} – {entry.Title}";
        var trackOf = Localizer.Format("Playback_TrackOf", status.NextTrackIndex + 1, entry.Tracks.Count);
        if (status.NextTrackIndex > 0 && status.CurrentItem == next && status.NextTrackIndex < entry.Tracks.Count)
        {
            _continueTeam = entry.TeamName;
            _continueTrack = $"{entry.Tracks[status.NextTrackIndex].Title} ({trackOf})";
            SetReady(ReadyState.Continuing, hasNext: true);
        }
        else
        {
            SetReady(ReadyState.NextTeam, hasNext: true);
        }

        // From the top, a sequence plays every track on one GO: "track 1 of 3" would mislead.
        var showTrack = entry.Tracks.Count > 1 && (entry.Sequence is null || status.NextTrackIndex > 0);
        return showTrack ? $"{text} · {trackOf}" : text;
    }

    private void SetReady(ReadyState state, bool hasNext)
    {
        _readyState = state;
        if (_hasNext != hasNext)
        {
            _hasNext = hasNext;
            GoCommand.RaiseCanExecuteChanged();
        }

        OnPropertyChanged(nameof(ReadyState));
        OnPropertyChanged(nameof(IsContinuing));
        OnPropertyChanged(nameof(ReadyTitle));
        OnPropertyChanged(nameof(ReadyText));
    }
}
