using CueRoster.Application.Teams;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Tests.Outputs;

/// <summary>A sequence's timing kept as a template and used for another entry.</summary>
public sealed class SequenceTemplateTests
{
    [Fact]
    public void A_template_keeps_the_timing_by_track_position_and_fits_another_entrys_tracks()
    {
        var mine = new[] { TrackId.New(), TrackId.New(), TrackId.New() };
        var sequence = new EntrySequence(
            TimeSpan.FromSeconds(5),
            [new TrackTransition(mine[1], TimeSpan.FromSeconds(3), true), new TrackTransition(mine[2], TimeSpan.Zero, false, Hold: true)],
            TimeSpan.FromSeconds(6),
            [new CuePoint(Guid.NewGuid(), mine[0], TimeSpan.FromSeconds(1), "Blue")])
        { FadeIn = TimeSpan.FromSeconds(2), Curve = FadeCurve.EqualPower };

        var template = SequenceTemplate.From("  Drill\n3 tracks ", sequence, mine);
        var theirs = new[] { TrackId.New(), TrackId.New() };
        var applied = template.ToSequence(theirs);

        Assert.Equal("Drill3 tracks", template.Name);
        Assert.Equal((TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(2), FadeCurve.EqualPower),
            (applied.StartDelay, applied.FadeOut!.Value, applied.FadeIn!.Value, applied.Curve));
        var only = Assert.Single(applied.Transitions);                       // the stop into a third track has no track here
        Assert.Equal((theirs[1], true), (only.Track, only.Crossfade));
        Assert.Empty(applied.CuePoints);                                     // cue points belong to the music
    }

    [Fact]
    public void A_hand_edited_template_is_brought_into_range()
    {
        var wild = new SequenceTemplate("", TimeSpan.FromHours(5), TimeSpan.FromSeconds(-3), null, (FadeCurve)9,
            [new TemplateTransition(1, TimeSpan.FromSeconds(4), true, true), new TemplateTransition(1, TimeSpan.Zero, false, false), new TemplateTransition(0, TimeSpan.Zero, false, false)]);

        var clean = wild.Clean();

        Assert.Equal(("?", EntrySequence.MaxWait, (TimeSpan?)null, FadeCurve.Linear), (clean.Name, clean.StartDelay, clean.FadeIn, clean.Curve));
        var transition = Assert.Single(clean.Transitions);
        Assert.False(transition.Crossfade);                                  // a stop cannot also be a crossfade
    }

    [Fact]
    public void A_crossfade_of_nothing_becomes_a_pause_and_a_long_one_is_shortened()
    {
        var wild = new SequenceTemplate("X", TimeSpan.Zero, null, null, FadeCurve.Linear,
            [new TemplateTransition(1, TimeSpan.Zero, true, false), new TemplateTransition(2, TimeSpan.FromMinutes(5), true, false)]);

        var clean = wild.Clean();

        Assert.False(clean.Transitions[0].Crossfade);
        Assert.Equal((true, EntrySequence.MaxCrossfade), (clean.Transitions[1].Crossfade, clean.Transitions[1].Duration));
    }
}
