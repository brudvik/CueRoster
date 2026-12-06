using CueRoster.Application.Updates;

namespace CueRoster.Application.Tests;

/// <summary>Looking for new versions, and never restarting by itself.</summary>
public sealed class UpdateTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task A_found_version_is_downloaded_and_waits_for_a_restart()
    {
        _host.Updater.Available = "0.2.0";

        var check = await _host.Send(new CheckForUpdates(Automatic: true));

        Assert.Equal(new UpdateCheck(UpdateState.Ready, "0.2.0"), check);
        Assert.False(_host.Updater.Applied);
    }

    [Fact]
    public async Task Turned_off_only_stops_the_automatic_look()
    {
        _host.Updater.Available = "0.2.0";
        await _host.Send(new SetCheckForUpdates(false));

        var automatic = await _host.Send(new CheckForUpdates(Automatic: true));
        var asked = await _host.Send(new CheckForUpdates(Automatic: false));

        Assert.Equal(UpdateState.UpToDate, automatic.State);
        Assert.Equal(UpdateState.Ready, asked.State);
        Assert.Equal(1, _host.Updater.Looks);
        Assert.False(_host.Settings.Load().CheckForUpdates);
    }

    [Fact]
    public async Task The_restart_is_handed_to_the_updater_only_when_asked()
    {
        _host.Updater.Available = "0.2.0";
        await _host.Send(new CheckForUpdates(Automatic: true));

        await _host.Send(new ApplyUpdateOnExit());

        Assert.True(_host.Updater.Applied);
    }
}

/// <summary>An updater that "finds" <see cref="Available"/>.</summary>
internal sealed class FakeUpdater : IAppUpdater
{
    public string? Available { get; set; }

    public int Looks { get; private set; }

    public bool Applied { get; private set; }

    public string? ReadyVersion { get; private set; }

    public Task<UpdateCheck> CheckAndDownloadAsync(CancellationToken cancellationToken)
    {
        Looks++;
        ReadyVersion = Available;
        return Task.FromResult(Available is null ? new UpdateCheck(UpdateState.UpToDate) : new UpdateCheck(UpdateState.Ready, Available));
    }

    public void ApplyAfterExit() => Applied = ReadyVersion is not null;
}
