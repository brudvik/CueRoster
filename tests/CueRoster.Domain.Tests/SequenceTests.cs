using CueRoster.Domain.Teams;

namespace CueRoster.Domain.Tests;

/// <summary>An entry's sequence: waits, transitions, fade and cue points.</summary>
public sealed class SequenceTests
{
    private readonly CompetitionEvent _evt = CompetitionEvent.Create("Event");
    private readonly EntryId _entry;
    private readonly TrackId _first;
    private readonly TrackId _second;

    public SequenceTests()
    {
        _entry = _evt.AddEntry(_evt.RegisterTeam("A"), "Show");
        _first = _evt.AttachTrack(_entry, "Entrance", TestAudio.Asset(30));
        _second = _evt.AttachTrack(_entry, "Routine", TestAudio.Asset(120));
    }

    [Fact]
    public void A_sequence_survives_saving_and_names_are_tidied()
    {
        var cue = Guid.NewGuid();
        _evt.SetSequence(_entry, new EntrySequence(
            TimeSpan.FromSeconds(5),
            [new TrackTransition(_second, TimeSpan.FromSeconds(2), Crossfade: true)],
            TimeSpan.FromSeconds(4),
            [new CuePoint(cue, _second, TimeSpan.FromSeconds(30), "  Lights blue ")]));

        var restored = CompetitionEvent.FromSnapshot(_evt.ToSnapshot()).GetEntry(_entry).Sequence!;

        Assert.Equal((TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(4)), (restored.StartDelay, restored.FadeOut));
        Assert.Equal(new TrackTransition(_second, TimeSpan.FromSeconds(2), true), restored.TransitionInto(_second));
        Assert.Equal(new CuePoint(cue, _second, TimeSpan.FromSeconds(30), "Lights blue"), Assert.Single(restored.CuePoints));
    }

    [Fact]
    public void A_stop_survives_saving_has_no_pause_and_is_never_a_crossfade()
    {
        _evt.SetSequence(_entry, EntrySequence.Straight with { Transitions = [new TrackTransition(_second, TimeSpan.FromSeconds(4), false, Hold: true)] });

        var restored = CompetitionEvent.FromSnapshot(_evt.ToSnapshot()).GetEntry(_entry).Sequence!;

        Assert.Equal(new TrackTransition(_second, TimeSpan.Zero, false, true), restored.TransitionInto(_second));
        Assert.Throws<DomainException>(() => _evt.SetSequence(_entry,
            EntrySequence.Straight with { Transitions = [new TrackTransition(_second, TimeSpan.FromSeconds(2), true, true)] }));
    }

    [Fact]
    public void Fade_in_curve_beats_and_cue_kinds_survive_saving()
    {
        var cue = new CuePoint(Guid.NewGuid(), _first, TimeSpan.FromSeconds(4), "Blue", CueKind.Light, " 12.5 ");
        _evt.SetSequence(_entry, EntrySequence.Straight with
        {
            CuePoints = [cue],
            FadeIn = TimeSpan.FromSeconds(3),
            Curve = FadeCurve.EqualPower,
            Beats = [new BeatGrid(_first, 120, TimeSpan.FromSeconds(0.25))],
        });

        var restored = CompetitionEvent.FromSnapshot(_evt.ToSnapshot()).GetEntry(_entry).Sequence!;

        Assert.Equal((TimeSpan.FromSeconds(3), FadeCurve.EqualPower), (restored.FadeIn, restored.Curve));
        Assert.Equal(cue with { Value = "12.5" }, Assert.Single(restored.CuePoints));
        Assert.Equal(TimeSpan.FromSeconds(2.25), restored.BeatsOf(_first)!.Nearest(TimeSpan.FromSeconds(2.1)));
        Assert.Throws<DomainException>(() => _evt.SetSequence(_entry,
            EntrySequence.Straight with { Beats = [new BeatGrid(_first, 300, TimeSpan.Zero)] }));
    }

    [Fact]
    public void A_track_without_a_transition_follows_straight_on()
    {
        _evt.SetSequence(_entry, EntrySequence.Straight);

        Assert.Equal(new TrackTransition(_second, TimeSpan.Zero, false), _evt.GetEntry(_entry).Sequence!.TransitionInto(_second));
    }

    [Fact]
    public void The_first_track_cannot_have_a_transition_and_cue_points_must_be_inside_their_track()
    {
        Assert.Throws<DomainException>(() => _evt.SetSequence(_entry,
            EntrySequence.Straight with { Transitions = [new TrackTransition(_first, TimeSpan.FromSeconds(1), false)] }));
        Assert.Throws<DomainException>(() => _evt.SetSequence(_entry,
            EntrySequence.Straight with { CuePoints = [new CuePoint(Guid.NewGuid(), _first, TimeSpan.FromSeconds(31), "Late")] }));
        Assert.Throws<DomainException>(() => _evt.SetSequence(_entry,
            EntrySequence.Straight with { FadeOut = TimeSpan.FromSeconds(61) }));
    }

    [Fact]
    public void Removing_a_track_drops_its_transition_and_cue_points_when_saved()
    {
        _evt.SetSequence(_entry, EntrySequence.Straight with
        {
            Transitions = [new TrackTransition(_second, TimeSpan.FromSeconds(3), false)],
            CuePoints = [new CuePoint(Guid.NewGuid(), _second, TimeSpan.FromSeconds(1), "Go")],
        });
        _evt.RemoveTrack(_entry, _second);

        var restored = CompetitionEvent.FromSnapshot(_evt.ToSnapshot()).GetEntry(_entry).Sequence!;

        Assert.Empty(restored.Transitions);
        Assert.Empty(restored.CuePoints);
    }
}
