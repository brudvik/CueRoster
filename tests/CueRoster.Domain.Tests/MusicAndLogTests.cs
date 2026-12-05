using CueRoster.Domain.Auditing;
using CueRoster.Domain.Music;

namespace CueRoster.Domain.Tests;

/// <summary>Audio assets, favorites and the change log.</summary>
public sealed class MusicAndLogTests
{
    private const string ValidHash = "ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789";

    [Fact]
    public void Audio_asset_hash_is_stored_in_lower_case()
    {
        var asset = new AudioAsset(ValidHash, "routine.mp3", TimeSpan.FromMinutes(3));

        Assert.Equal(ValidHash.ToLowerInvariant(), asset.ContentHash);
    }

    [Fact]
    public void Audio_assets_with_the_same_values_are_equal()
    {
        var a = new AudioAsset(ValidHash, "routine.mp3", TimeSpan.FromMinutes(3));
        var b = new AudioAsset(ValidHash.ToLowerInvariant(), "routine.mp3", TimeSpan.FromMinutes(3));

        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("zz23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void Malformed_hash_is_rejected(string hash)
    {
        var error = Assert.Throws<DomainException>(() => new AudioAsset(hash, "a.mp3", TimeSpan.FromSeconds(1)));

        Assert.Equal(DomainErrorCode.InvalidAudioAsset, error.Code);
    }

    [Fact]
    public void Audio_asset_needs_a_positive_duration()
    {
        var error = Assert.Throws<DomainException>(() => new AudioAsset(ValidHash, "a.mp3", TimeSpan.Zero));

        Assert.Equal(DomainErrorCode.InvalidDuration, error.Code);
    }

    [Fact]
    public void Favorites_keep_their_order_and_can_be_moved_renamed_and_removed()
    {
        var evt = CompetitionEvent.Create("Event");
        var break1 = evt.AddFavorite("Break music 1", TestAudio.Asset(240));
        var fanfare = evt.AddFavorite("Fanfare", TestAudio.Asset(18));
        var prizes = evt.AddFavorite("Prize-giving", TestAudio.Asset(95));

        evt.MoveFavorite(prizes, 0);
        evt.RenameFavorite(fanfare, "Short fanfare");
        evt.RemoveFavorite(break1);

        Assert.Equal(["Prize-giving", "Short fanfare"], evt.Favorites.Select(favorite => favorite.Title));
    }

    [Fact]
    public void Change_log_keeps_entries_in_the_order_they_were_added()
    {
        var log = new ChangeLog();
        var zone = ZoneId.New();
        var first = new ChangeLogEntry(DateTimeOffset.UnixEpoch, "Ingrid", "PC-1", zone, "MoveProgramItem", "{}");
        var second = first with { Timestamp = first.Timestamp.AddMinutes(1), Action = "AddBreak" };

        log.Append(first);
        log.Append(second);

        Assert.Equal([first, second], log.Entries);
    }

    [Fact]
    public void Change_log_entries_cannot_be_changed_even_by_casting_the_list()
    {
        var log = new ChangeLog();
        log.Append(new ChangeLogEntry(DateTimeOffset.UnixEpoch, "Ingrid", "PC-1", null, "AddHall", "{}"));
        var asCollection = Assert.IsAssignableFrom<ICollection<ChangeLogEntry>>(log.Entries);

        Assert.True(asCollection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => asCollection.Clear());
        Assert.Single(log.Entries);
    }
}
