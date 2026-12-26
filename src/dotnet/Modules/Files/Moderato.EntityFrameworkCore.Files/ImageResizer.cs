using SkiaSharp;

namespace Moderato.EntityFrameworkCore.Files;

// Decodes an image and writes it again as WebP at most the given size: metadata is not carried over.
internal static class ImageResizer
{
    // Checked on the header, before a single pixel is unpacked: a small file can hold a huge image.
    public const long MaxPixels = 50_000_000;

    private const int Quality = 80;

    // True: the header says more pixels than we unpack. Not an image: false (the type check is elsewhere).
    public static bool HasTooManyPixels(Stream content)
    {
        using var codec = SKCodec.Create(content);
#pragma warning disable CA1508
        return codec is not null && (long)codec.Info.Width * codec.Info.Height > MaxPixels;
#pragma warning restore CA1508
    }

    // Null: the content is no image, or has too many pixels.
    public static byte[]? Resize(byte[] content, int maxWidth, int maxHeight)
    {
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        // The analyzer takes the annotation of SKCodec.Create for always true; it returns null for no image.
#pragma warning disable CA1508
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return null;

#pragma warning restore CA1508
        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
            return null;

        using var upright = Upright(decoded, codec.EncodedOrigin);
        var scale = Math.Min(1d, Math.Min((double)maxWidth / upright.Width, (double)maxHeight / upright.Height));
        var info = new SKImageInfo(
            Math.Max(1, (int)Math.Round(upright.Width * scale)),
            Math.Max(1, (int)Math.Round(upright.Height * scale)));
        using var resized = upright.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (resized is null)
            return null;

        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, Quality);
        return encoded?.ToArray();
    }

    // Phones store a photo as the sensor saw it and an orientation next to it.
    private static SKBitmap Upright(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        var turns = origin switch
        {
            SKEncodedOrigin.BottomRight => 2,
            SKEncodedOrigin.RightTop => 1,
            SKEncodedOrigin.LeftBottom => 3,
            _ => 0,
        };
        if (turns == 0)
            return bitmap.Copy();

        var isSideways = turns != 2;
        var turned = new SKBitmap(
            isSideways ? bitmap.Height : bitmap.Width,
            isSideways ? bitmap.Width : bitmap.Height);
        using var canvas = new SKCanvas(turned);
        canvas.Translate(turned.Width / 2f, turned.Height / 2f);
        canvas.RotateDegrees(turns * 90);
        canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);
        canvas.DrawBitmap(bitmap, 0, 0);
        return turned;
    }
}
