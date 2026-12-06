using CueRoster.Domain.Music;

namespace CueRoster.Domain.Tests;

/// <summary>Playing every track at the common loudness, without clipping.</summary>
public sealed class LoudnessTests
{
    [Fact]
    public void A_loud_track_is_lowered_to_the_target()
    {
        var gain = Loudness.Create(-8.0, 1.0).Gain();

        Assert.Equal(Math.Pow(10, -6.0 / 20), gain, 6);
    }

    [Fact]
    public void A_quiet_track_is_raised_only_as_far_as_its_peak_allows()
    {
        var gain = Loudness.Create(-20.0, 0.5).Gain();

        Assert.Equal(Loudness.PeakCeiling / 0.5, gain, 6);
    }

    [Fact]
    public void A_quiet_track_that_already_peaks_is_not_raised()
    {
        Assert.Equal(1.0, Loudness.Create(-20.0, 0.99).Gain(), 6);
    }

    [Theory]
    [InlineData(double.NaN, 0.5)]
    [InlineData(-80.0, 0.5)]
    [InlineData(-10.0, 0.0)]
    public void Impossible_measurements_are_rejected(double lufs, double peak) =>
        Assert.Throws<DomainException>(() => Loudness.Create(lufs, peak));

    [Fact]
    public void Measurements_are_saved_and_applied_to_every_use_of_the_file()
    {
        var evt = CompetitionEvent.Create("Event");
        var asset = TestAudio.Asset(120);
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        evt.AttachTrack(entry, "One", asset);
        evt.AddFavorite("Same song", asset);
        Assert.Equal([asset.ContentHash], evt.GetUnmeasuredAudio());

        Assert.Equal(2, evt.ApplyLoudness(asset.ContentHash, Loudness.Create(-9, 0.98)));

        var restored = CompetitionEvent.FromSnapshot(evt.ToSnapshot());
        Assert.Equal(-9, restored.Favorites[0].Asset.Loudness!.Integrated);
        Assert.Empty(restored.GetUnmeasuredAudio());
    }

    [Fact]
    public void Undo_keeps_measurements_made_since_the_step()
    {
        var evt = CompetitionEvent.Create("Event");
        var asset = TestAudio.Asset(120);
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        evt.AttachTrack(entry, "One", asset);
        var before = evt.ToSnapshot();                 // the undo step
        evt.ApplyLoudness(asset.ContentHash, Loudness.Create(-9, 0.98)); // measured meanwhile

        evt.RestoreState(before);

        Assert.Empty(evt.GetUnmeasuredAudio());
    }
}
