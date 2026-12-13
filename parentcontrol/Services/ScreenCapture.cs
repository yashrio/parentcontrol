using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace parentcontrol.Services;

/// <summary>
/// 一张压缩好的屏幕截图。
/// </summary>
public sealed record ScreenImage(byte[] Jpeg, int Width, int Height);

/// <summary>
/// 截取主屏幕并压成 JPEG。
/// </summary>
public static class ScreenCapture
{
    public const int DefaultMaxWidth = 1280;
    public const long DefaultJpegQuality = 60;

    /// <summary>
    /// 等比缩放到不超过 maxWidth 宽，返回缩放后的尺寸。
    /// </summary>
    public static (int Width, int Height) FitWithin(int width, int height, int maxWidth)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (maxWidth <= 0 || width <= maxWidth)
        {
            return (width, height);
        }

        var scaledHeight = (int)Math.Round((double)height * maxWidth / width, MidpointRounding.AwayFromZero);
        return (maxWidth, Math.Max(1, scaledHeight));
    }

    /// <summary>
    /// 截取主屏幕。锁屏时截不到画面，调用方应事先判断是否处于锁屏状态。
    /// </summary>
    public static ScreenImage CapturePrimaryScreen(
        int maxWidth = DefaultMaxWidth,
        long jpegQuality = DefaultJpegQuality)
    {
        var bounds = Screen.PrimaryScreen?.Bounds ?? SystemInformation.VirtualScreen;

        using var full = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(full))
        {
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
        }

        var (width, height) = FitWithin(bounds.Width, bounds.Height, maxWidth);
        if (width == bounds.Width && height == bounds.Height)
        {
            return Encode(full, width, height, jpegQuality);
        }

        using var scaled = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(scaled))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(full, new Rectangle(0, 0, width, height));
        }

        return Encode(scaled, width, height, jpegQuality);
    }

    private static ScreenImage Encode(Bitmap image, int width, int height, long quality)
    {
        var jpegCodec = ImageCodecInfo.GetImageEncoders().First(codec => codec.MimeType == "image/jpeg");
        using var encoderParameters = new EncoderParameters(1);
        encoderParameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);

        using var stream = new MemoryStream();
        image.Save(stream, jpegCodec, encoderParameters);
        return new ScreenImage(stream.ToArray(), width, height);
    }
}
