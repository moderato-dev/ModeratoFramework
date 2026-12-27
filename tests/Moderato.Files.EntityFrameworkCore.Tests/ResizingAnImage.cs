using SkiaSharp;

namespace Moderato.Files.EntityFrameworkCore.Tests;

public sealed class ResizingAnImage
{
    internal static byte[] Webp(int width, int height) => Encode(width, height, SKEncodedImageFormat.Webp);

    internal static byte[] Png(int width, int height) => Encode(width, height, SKEncodedImageFormat.Png);

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 100).ToArray();
    }

    private static SKImageInfo InfoOf(byte[] webp)
    {
        using var codec = SKCodec.Create(new MemoryStream(webp))!;
        return codec.Info;
    }

    [Fact]
    public void An_image_shrinks_into_the_box_and_keeps_its_proportions()
    {
        var webp = ImageResizer.Resize(Png(200, 100), 50, 50)!;

        var info = InfoOf(webp);
        Assert.Equal((50, 25), (info.Width, info.Height));
    }

    [Fact]
    public void An_image_never_grows()
    {
        var info = InfoOf(ImageResizer.Resize(Png(20, 10), 500, 500)!);

        Assert.Equal((20, 10), (info.Width, info.Height));
    }

    [Fact]
    public void The_result_is_webp()
    {
        var webp = ImageResizer.Resize(Png(40, 40), 10, 10)!;

        Assert.Equal("RIFF"u8.ToArray(), webp[..4]);
        Assert.Equal("WEBP"u8.ToArray(), webp[8..12]);
    }

    [Fact]
    public void Content_that_is_no_image_gives_nothing()
    {
        Assert.Null(ImageResizer.Resize("%PDF-1.4 not an image"u8.ToArray(), 10, 10));
    }

    [Fact]
    public void An_image_with_too_many_pixels_is_refused_before_it_is_unpacked()
    {
        // 8000 x 8000 of one colour is a few KB as PNG, but 64 million pixels once unpacked.
        Assert.Null(ImageResizer.Resize(Png(8000, 8000), 10, 10));
    }

    [Fact]
    public void A_photo_that_lies_on_its_side_is_turned_upright()
    {
        // Orientation 6 (right top): the sensor image of 40 x 20 is shown 20 x 40.
        var jpeg = SidewaysJpeg(40, 20);

        var info = InfoOf(ImageResizer.Resize(jpeg, 100, 100)!);

        Assert.Equal((20, 40), (info.Width, info.Height));
    }

    [Fact]
    public void Location_data_and_other_metadata_are_removed()
    {
        var jpeg = SidewaysJpeg(40, 20);
        byte[] xmp = [.. "http://ns.adobe.com/xap/1.0/\0"u8, .. "<x:xmpmeta>gps</x:xmpmeta>"u8];
        var withXmp = new byte[] { 0xFF, 0xE1, 0, (byte)(xmp.Length + 2) };
        var source = (byte[])[.. jpeg[..2], .. withXmp, .. xmp, .. jpeg[2..]];

        var webp = ImageResizer.Resize(source, 100, 100)!;

        Assert.DoesNotContain("EXIF"u8.ToArray(), Chunks(webp));
        Assert.DoesNotContain("XMP "u8.ToArray(), Chunks(webp));
    }

    // The four-letter names of the RIFF chunks of a WebP file.
    private static List<byte[]> Chunks(byte[] webp)
    {
        var names = new List<byte[]>();
        for (var at = 12; at + 8 <= webp.Length;)
        {
            names.Add(webp[at..(at + 4)]);
            at += 8 + (int)BitConverter.ToUInt32(webp, at + 4) + (int)(BitConverter.ToUInt32(webp, at + 4) & 1);
        }

        return names;
    }

    private static byte[] SidewaysJpeg(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Blue);
        using var image = SKImage.FromBitmap(bitmap);
        var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
        // APP1 Exif segment, little endian, one entry: orientation = 6.
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, 0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x06, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }
}
