using CueRoster.Application.Branding;
using CueRoster.Domain;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports;

/// <summary>
/// <see cref="ILogoReader"/> with SkiaSharp: accepts PNG, JPEG and WebP
/// pictures of a sensible size and picks their main colour.
/// </summary>
public sealed class LogoReader : ILogoReader
{
    // A logo from another computer could be a "decompression bomb": a small
    // file that unpacks into billions of pixels. The size is read from the
    // header first and checked before anything is decoded.
    private const int MaxSide = 8000;
    private const long MaxPixels = 40_000_000;

    // A logo is a mark, not a ribbon: a 1×8000 strip would be blown up into
    // gigabytes when shown at a sensible width.
    private const int MaxAspect = 20;

    /// <inheritdoc />
    public string? ReadAccent(string path)
    {
        using var codec = SKCodec.Create(path);
        if (codec is null || !IsSupported(codec))
        {
            throw new DomainException(DomainErrorCode.InvalidImage, "The file is not a PNG, JPEG or WebP picture.");
        }

        var info = codec.Info;
        if (!IsSafeSize(info))
        {
            throw new DomainException(
                DomainErrorCode.InvalidImage, $"The picture is {info.Width}×{info.Height} pixels; at most {MaxSide} on a side, and not a thin strip.");
        }

        using var bitmap = SKBitmap.Decode(codec)
            ?? throw new DomainException(DomainErrorCode.InvalidImage, "The picture is damaged.");

        // The colour of a logo shows at any size: 64 pixels across is plenty and keeps this quick.
        var scale = Math.Min(1.0, 64.0 / Math.Max(bitmap.Width, bitmap.Height));
        var small = new SKImageInfo(Math.Max(1, (int)(bitmap.Width * scale)), Math.Max(1, (int)(bitmap.Height * scale)));
        using var sample = bitmap.Resize(small, new SKSamplingOptions(SKFilterMode.Linear)) ?? bitmap.Copy();
        var color = AccentPicker.Pick(sample.Pixels);
        return color is { } c ? $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}" : null;
    }

    /// <inheritdoc />
    public bool IsUsable(string path)
    {
        using var codec = Open(path);
        return codec is not null;
    }

    /// <summary>
    /// Opens a picture for decoding when its header shows a supported format
    /// and a safe size; otherwise <see langword="null"/>. Never throws.
    /// </summary>
    /// <param name="path">The picture file.</param>
    /// <returns>The codec, to be disposed by the caller, or <see langword="null"/>.</returns>
    internal static SKCodec? Open(string path)
    {
        try
        {
            var codec = SKCodec.Create(path);
            if (codec is not null && IsSupported(codec) && IsSafeSize(codec.Info))
            {
                return codec;
            }

            codec?.Dispose();
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsSupported(SKCodec codec) =>
        codec.EncodedFormat is SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp;

    private static bool IsSafeSize(SKImageInfo info) =>
        info.Width > 0 && info.Height > 0 && info.Width <= MaxSide && info.Height <= MaxSide
        && (long)info.Width * info.Height <= MaxPixels
        && Math.Max(info.Width, info.Height) <= (long)Math.Min(info.Width, info.Height) * MaxAspect;
}

/// <summary>Picks the main colour of a logo.</summary>
internal static class AccentPicker
{
    private const int Bins = 36;

    /// <summary>
    /// Groups the clearly coloured pixels by hue and returns the average of
    /// the largest group. Transparent, grey, near-white and near-black pixels
    /// are ignored: they are the background and the lettering, not the colour
    /// people know the club by. Returns <see langword="null"/> when too few
    /// pixels are coloured (a black and white logo).
    /// </summary>
    /// <param name="pixels">The logo's pixels.</param>
    /// <returns>The colour, or <see langword="null"/>.</returns>
    public static SKColor? Pick(IReadOnlyList<SKColor> pixels)
    {
        var weight = new double[Bins];
        var red = new double[Bins];
        var green = new double[Bins];
        var blue = new double[Bins];
        var opaque = 0;
        foreach (var pixel in pixels)
        {
            if (pixel.Alpha < 128)
            {
                continue;
            }

            opaque++;
            pixel.ToHsv(out var hue, out var saturation, out var value);
            if (saturation < 25 || value < 18 || (value > 98 && saturation < 35))
            {
                continue;
            }

            // Strong colours count for more than washed-out ones of the same hue.
            var bin = (int)(hue / (360f / Bins)) % Bins;
            var w = saturation / 100.0 * (value / 100.0);
            weight[bin] += w;
            red[bin] += pixel.Red * w;
            green[bin] += pixel.Green * w;
            blue[bin] += pixel.Blue * w;
        }

        var best = Array.IndexOf(weight, weight.Max());
        var coloured = weight.Sum();
        if (opaque == 0 || coloured < opaque * 0.03 || weight[best] <= 0)
        {
            return null;
        }

        return new SKColor(
            (byte)Math.Round(red[best] / weight[best]),
            (byte)Math.Round(green[best] / weight[best]),
            (byte)Math.Round(blue[best] / weight[best]));
    }
}
