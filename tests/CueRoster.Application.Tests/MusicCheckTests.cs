using CueRoster.Application.Events;
using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Tests;

/// <summary>The check before the show finds music with silence, and trims it.</summary>
public sealed class MusicCheckTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Silence_is_reported_and_gone_after_trimming()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var team = await _host.Send(new RegisterTeam("Fjordbyen", null));
        var entry = await _host.Send(new AddEntry(team, "Show", null, null));
        var asset = TestHost.Audio(120) with
        {
            Loudness = Loudness.Create(-10, 0.9) with { LeadingSilence = TimeSpan.FromSeconds(4), TrailingSilence = TimeSpan.Zero },
        };
        var track = await _host.Send(new AttachTrack(entry, "Show", asset, null));

        var issue = Assert.Single(await _host.Query(new GetValidationIssues()), i => i.Kind == ValidationIssueKind.TrackWithSilence);
        Assert.Equal((track, TimeSpan.FromSeconds(4)), (issue.Track!.Value, issue.Silence!.Value.Start));

        Assert.True(await _host.Send(new TrimSilence(entry, track)));

        Assert.DoesNotContain(await _host.Query(new GetValidationIssues()), i => i.Kind == ValidationIssueKind.TrackWithSilence);
    }
}
