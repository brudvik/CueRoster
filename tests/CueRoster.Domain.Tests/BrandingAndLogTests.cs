using CueRoster.Domain.Auditing;
using CueRoster.Domain.Branding;

namespace CueRoster.Domain.Tests;

/// <summary>The organiser's logo and colour, and merging change logs.</summary>
public sealed class BrandingAndLogTests
{
    private const string Hash = "ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789";

    [Theory]
    [InlineData("#1425d4", "#1425D4")]
    [InlineData("1425D4", "#1425D4")]
    [InlineData(" #c01020 ", "#C01020")]
    public void Colours_are_written_one_way(string typed, string stored) =>
        Assert.Equal(stored, BrandColor.Normalize(typed));

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GGGGGG")]
    [InlineData("")]
    public void Anything_but_a_hex_colour_is_refused(string typed)
    {
        Assert.False(BrandColor.IsValid(typed));
        Assert.Equal(DomainErrorCode.InvalidColor, Assert.Throws<DomainException>(() => BrandColor.Normalize(typed)).Code);
    }

    [Fact]
    public void The_chosen_colour_wins_then_the_logos_then_CueRoster_blue()
    {
        var evt = CompetitionEvent.Create("Spring");
        Assert.Equal(BrandColor.Default, evt.EffectiveAccent);

        evt.SetLogo(new EventLogo(Hash, "club.png", "#108030"));
        Assert.Equal("#108030", evt.EffectiveAccent);

        evt.SetAccentColor("#6d28d9");
        Assert.Equal("#6D28D9", evt.EffectiveAccent);

        evt.SetAccentColor("  ");
        Assert.Equal("#108030", evt.EffectiveAccent);
    }

    [Fact]
    public void The_logo_and_colour_survive_a_snapshot_and_older_files_have_none()
    {
        var evt = CompetitionEvent.Create("Spring");
        evt.SetLogo(new EventLogo(Hash, "club.png", null));
        evt.SetAccentColor("#C01020");

        var restored = CompetitionEvent.FromSnapshot(evt.ToSnapshot());
        var older = CompetitionEvent.FromSnapshot(evt.ToSnapshot() with { Branding = null });

        Assert.Equal(Hash.ToLowerInvariant(), restored.Logo!.ContentHash);
        Assert.Equal("club.png", restored.Logo.FileName);
        Assert.Equal("#C01020", restored.AccentColor);
        Assert.Contains(Hash.ToLowerInvariant(), restored.GetReferencedMedia());
        Assert.Null(older.Logo);
        Assert.Equal(BrandColor.Default, older.EffectiveAccent);
    }

    [Fact]
    public void A_logo_needs_a_real_content_hash() =>
        Assert.Equal(DomainErrorCode.InvalidImage, Assert.Throws<DomainException>(() => new EventLogo("not-a-hash", "club.png", null)).Code);

    [Fact]
    public void Merging_adds_only_new_entries_and_keeps_the_log_in_time_order()
    {
        var log = new ChangeLog();
        var start = new DateTimeOffset(2027, 3, 13, 10, 0, 0, TimeSpan.Zero);
        var created = Line(start, "CreateEvent");
        var played = Line(start.AddMinutes(30), "PlayedTrack");
        log.Append(created);
        log.Append(played);

        var floor = Line(start.AddMinutes(10), "SetOperator");
        var added = log.Merge([created, floor, floor]);

        Assert.Equal(1, added);
        Assert.Equal([created, floor, played], log.Entries);
        Assert.Equal(0, log.Merge([created, floor]));
    }

    private static ChangeLogEntry Line(DateTimeOffset at, string action) => new(at, "Kari", "FLOOR-A-PC", null, action, "{}");
}
