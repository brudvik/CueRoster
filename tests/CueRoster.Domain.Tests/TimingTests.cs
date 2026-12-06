using CueRoster.Domain.Music;

namespace CueRoster.Domain.Tests;

/// <summary>Planned times, the speaker's text and silence in music files.</summary>
public sealed class TimingTests
{
    [Fact]
    public void Times_texts_and_silence_survive_saving()
    {
        var evt = CompetitionEvent.Create("Event");
        var zone = evt.AddZone(evt.AddHall("Hall A"), "Zone 1");
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        evt.AttachTrack(entry, "One", TestAudio.Asset(120) with
        {
            Loudness = Loudness.Create(-10, 0.9) with { LeadingSilence = TimeSpan.FromSeconds(3), TrailingSilence = TimeSpan.FromSeconds(4) },
        });
        evt.ScheduleEntry(zone, entry);
        var lunch = evt.AddBreak(zone, "Lunch");
        evt.SetSchedule(zone, new TimeOnly(10, 0), TimeSpan.FromMinutes(2));
        evt.SetBreakDuration(zone, lunch, TimeSpan.FromMinutes(45));
        evt.SetAnnouncement(entry, "  Give them a big hand!\nCoach: Kari  ");

        var restored = CompetitionEvent.FromSnapshot(evt.ToSnapshot());

        var runOrder = restored.GetRunOrder(zone);
        Assert.Equal((new TimeOnly(10, 0), TimeSpan.FromMinutes(2)), (runOrder.StartTime, runOrder.Changeover));
        Assert.Equal(TimeSpan.FromMinutes(45), runOrder.Items[1].Duration);
        Assert.Equal("Give them a big hand!\nCoach: Kari", restored.GetEntry(entry).Announcement);
        Assert.Equal(TimeSpan.FromSeconds(3), restored.GetEntry(entry).Tracks[0].Asset.Loudness!.LeadingSilence);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public void A_changeover_must_be_between_zero_and_an_hour(int minutes)
    {
        var evt = CompetitionEvent.Create("Event");
        var zone = evt.AddZone(evt.AddHall("Hall A"), "Zone 1");

        Assert.Throws<DomainException>(() => evt.SetSchedule(zone, null, TimeSpan.FromMinutes(minutes)));
    }

    [Fact]
    public void Only_a_break_has_a_length()
    {
        var evt = CompetitionEvent.Create("Event");
        var zone = evt.AddZone(evt.AddHall("Hall A"), "Zone 1");
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        var line = evt.ScheduleEntry(zone, entry);

        Assert.Throws<DomainException>(() => evt.SetBreakDuration(zone, line, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Noticeable_silence_is_trimmed_with_a_margin_and_short_silence_is_left()
    {
        var evt = CompetitionEvent.Create("Event");
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        var silent = Silent(lead: 3.0, tail: 5.0);
        var track = evt.AttachTrack(entry, "Silent", silent);
        var tight = evt.AttachTrack(entry, "Tight", Silent(lead: 0.4, tail: 1.0));

        Assert.True(evt.TrimSilence(entry, track));
        var trimmed = evt.GetEntry(entry).FindTrack(track)!;
        Assert.Equal((TimeSpan.FromSeconds(2.75), TimeSpan.FromSeconds(115.5)), (trimmed.Start, trimmed.End!.Value));
        Assert.Null(trimmed.SuggestSilenceTrim());   // done: nothing left worth trimming
        Assert.False(evt.TrimSilence(entry, tight));
    }

    private static AudioAsset Silent(double lead, double tail) =>
        TestAudio.Asset(120) with
        {
            Loudness = Loudness.Create(-10, 0.9) with
            {
                LeadingSilence = TimeSpan.FromSeconds(lead),
                TrailingSilence = TimeSpan.FromSeconds(tail),
            },
        };
}
