using SkiaSharp;

namespace SecondChapter.Infrastructure.Profiles;

public sealed record ProcessedPhoto(byte[] Clear, byte[] Blurred, int Width, int Height);

/// <summary>
/// Decodes an uploaded photo, applies its EXIF orientation, re-encodes it as JPEG (which drops all metadata,
/// including GPS location) at most 1600 px on the long side, and makes a heavily blurred copy for rung 1.
/// SkiaSharp (MIT).
/// </summary>
public static class PhotoProcessor
{
    private const int MaxSide = 1600;

    public static ProcessedPhoto? Process(byte[] input)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(input));
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Heif))
        {
            return null;
        }

        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null || decoded.Width < 200 || decoded.Height < 200)
        {
            return null; // too small to be a useful profile photo
        }

        using var oriented = Orient(decoded, codec.EncodedOrigin);
        var scale = Math.Min(1.0, (double)MaxSide / Math.Max(oriented.Width, oriented.Height));
        var w = Math.Max(1, (int)(oriented.Width * scale));
        var h = Math.Max(1, (int)(oriented.Height * scale));
        using var resized = oriented.Resize(new SKImageInfo(w, h), new SKSamplingOptions(SKCubicResampler.Mitchell)) ?? oriented.Copy();

        var clear = Encode(resized, 85);

        // Blur: shrink to a tiny image first so no detail survives, then scale up and blur.
        var tiny = new SKImageInfo(Math.Max(8, w / 40), Math.Max(8, h / 40));
        using var small = resized.Resize(tiny, new SKSamplingOptions(SKFilterMode.Linear));
        using var surface = SKSurface.Create(new SKImageInfo(w, h));
        using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(24, 24) })
        using (var smallImage = SKImage.FromBitmap(small))
        {
            surface.Canvas.DrawImage(smallImage, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear), paint);
        }

        using var blurredImage = surface.Snapshot();
        using var blurredData = blurredImage.Encode(SKEncodedImageFormat.Jpeg, 70);
        return new ProcessedPhoto(clear, blurredData.ToArray(), w, h);
    }

    private static byte[] Encode(SKBitmap bitmap, int quality)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
        return data.ToArray();
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return source.Copy();
        }

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(result);
        switch (origin)
        {
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180, source.Width / 2f, source.Height / 2f); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(result.Width, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, result.Height); canvas.RotateDegrees(270); break;
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1, source.Width / 2f, 0); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1, 0, source.Height / 2f); break;
        }

        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        return result;
    }
}
