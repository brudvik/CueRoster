using System.Text;
using CueRoster.Application;
using CueRoster.Application.Auditing;
using CueRoster.Application.Branding;
using CueRoster.Application.Events;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Reports;
using CueRoster.Domain;
using CueRoster.Domain.Branding;
using CueRoster.Infrastructure.Reports;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace CueRoster.Infrastructure.Tests;

/// <summary>The organiser's logo and colour: added, checked, saved, undone and printed.</summary>
public sealed class BrandingTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task The_logo_and_its_colour_travel_with_the_document()
    {
        var organiser = await NewEventAsync("organiser");
        var logo = await organiser.SendAsync(new ImportLogo(Picture("club.png", SKColors.White, new SKColor(0xC0, 0x10, 0x20))));
        await organiser.SendAsync(new SetEventLogo(logo));
        var path = _temp.Combine("Spring.cueroster");
        await organiser.SendAsync(new SaveEvent(path));

        var volunteer = Pc("volunteer");
        await volunteer.SendAsync(new OpenEvent(path));
        var branding = await volunteer.QueryAsync(new GetEventBranding());

        Assert.Equal("club.png", branding.LogoFileName);
        Assert.True(File.Exists(branding.LogoPath));
        Assert.Equal(logo.Accent, branding.LogoAccent);
        Assert.Equal(logo.Accent, branding.Accent);
        AssertClose(new SKColor(0xC0, 0x10, 0x20), branding.Accent);
    }

    [Fact]
    public async Task A_chosen_colour_wins_over_the_logo_until_it_is_cleared()
    {
        var pc = await NewEventAsync("pc");
        var logo = await pc.SendAsync(new ImportLogo(Picture("club.png", SKColors.Transparent, new SKColor(0x10, 0x80, 0x30))));
        await pc.SendAsync(new SetEventLogo(logo));

        await pc.SendAsync(new SetEventAccent("6d28d9"));
        Assert.Equal("#6D28D9", (await pc.QueryAsync(new GetEventBranding())).Accent);

        await pc.SendAsync(new SetEventAccent(null));
        var accent = (await pc.QueryAsync(new GetEventBranding())).Accent;
        Assert.Equal(logo.Accent, accent);
        AssertClose(new SKColor(0x10, 0x80, 0x30), accent);
    }

    [Fact]
    public async Task A_black_and_white_logo_keeps_CueRoster_blue()
    {
        var pc = await NewEventAsync("pc");
        var logo = await pc.SendAsync(new ImportLogo(Picture("mono.png", SKColors.White, SKColors.Black)));

        Assert.Null(logo.Accent);
        await pc.SendAsync(new SetEventLogo(logo));
        Assert.Equal(BrandColor.Default, (await pc.QueryAsync(new GetEventBranding())).Accent);
    }

    [Fact]
    public async Task Undo_takes_the_logo_away_again_and_the_lock_keeps_it()
    {
        var pc = await NewEventAsync("pc");
        var logo = await pc.SendAsync(new ImportLogo(Picture("club.png", SKColors.White, SKColors.Red)));
        await pc.SendAsync(new SetEventLogo(logo));

        await pc.SendAsync(new Undo());
        Assert.Null((await pc.QueryAsync(new GetEventBranding())).LogoFileName);

        await pc.SendAsync(new LockSetup());
        var refused = await Assert.ThrowsAsync<DomainException>(() => pc.SendAsync(new SetEventLogo(logo)));
        Assert.Equal(DomainErrorCode.SetupLocked, refused.Code);
    }

    [Fact]
    public async Task A_file_that_is_not_a_picture_is_refused_and_not_stored()
    {
        var pc = await NewEventAsync("pc");
        var fake = _temp.Combine("logo.png");
        await File.WriteAllTextAsync(fake, "<svg>not a png</svg>");

        var refused = await Assert.ThrowsAsync<DomainException>(() => pc.SendAsync(new ImportLogo(fake)));

        Assert.Equal(DomainErrorCode.InvalidImage, refused.Code);
        Assert.Empty(Directory.EnumerateFiles(_temp.Combine("pc-media"), "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData(9000, 4)]   // too wide to decode safely
    [InlineData(2, 400)]    // a thin strip, blown up to gigabytes when shown at a sensible width
    public void A_picture_unsafe_to_decode_is_refused_on_import_and_when_it_comes_in_a_document(int width, int height)
    {
        var path = _temp.Combine("huge.png");
        using (var bitmap = new SKBitmap(width, height))
        using (var data = bitmap.Encode(SKEncodedImageFormat.Png, 100))
        using (var file = File.Create(path))
        {
            data.SaveTo(file);
        }

        var refused = Assert.Throws<DomainException>(() => new LogoReader().ReadAccent(path));
        Assert.Equal(DomainErrorCode.InvalidImage, refused.Code);
        Assert.False(new LogoReader().IsUsable(path));
        Assert.True(new LogoReader().IsUsable(Picture("club.png", SKColors.White, SKColors.Red)));
        Assert.False(new LogoReader().IsUsable(_temp.Combine("gone.png")));
    }

    [Fact]
    public void A_report_prints_the_logo_and_survives_a_missing_one()
    {
        var withLogo = _temp.Combine("with.pdf");
        var missing = _temp.Combine("missing.pdf");
        var logo = Picture("club.png", SKColors.White, SKColors.Red);

        new ReportWriter().Write(ReportTests.Program(5), new ReportBranding(logo, "#C01020"), ReportFormat.Pdf, withLogo);
        new ReportWriter().Write(ReportTests.Program(5), new ReportBranding(_temp.Combine("gone.png"), "#C01020"), ReportFormat.Pdf, missing);

        Assert.Contains("/Subtype /Image", Encoding.Latin1.GetString(File.ReadAllBytes(withLogo)), StringComparison.Ordinal);
        Assert.Contains("/Subtype /Image", Encoding.Latin1.GetString(File.ReadAllBytes(missing)), StringComparison.Ordinal);  // CueRoster's own logo
    }

    // Scaling the logo down blends the disc's edge with the background, so the colour is close, not exact.
    private static void AssertClose(SKColor expected, string actual)
    {
        var color = SKColor.Parse(actual);
        Assert.True(
            Math.Abs(color.Red - expected.Red) <= 12 && Math.Abs(color.Green - expected.Green) <= 12 && Math.Abs(color.Blue - expected.Blue) <= 12,
            $"{actual} is not close to {expected}.");
    }

    /// <summary>Draws a small logo: a coloured disc on a background, saved as PNG.</summary>
    private string Picture(string name, SKColor background, SKColor disc)
    {
        var path = _temp.Combine(name);
        using var bitmap = new SKBitmap(120, 80);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = disc, IsAntialias = false })
        {
            canvas.Clear(background);
            canvas.DrawCircle(60, 40, 30, paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var file = File.Create(path);
        data.SaveTo(file);
        return path;
    }

    private async Task<IDispatcher> NewEventAsync(string name)
    {
        var pc = Pc(name);
        await pc.SendAsync(new CreateEvent("Vårstevnet", null));
        return pc;
    }

    private IDispatcher Pc(string name) =>
        new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure(_temp.Combine(name + "-media"))
            .BuildServiceProvider()
            .GetRequiredService<IDispatcher>();
}
