using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ImageMagick;

namespace MyThumbsApp;

public static class ImageHelper
{
    public static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".ico", ".tif", ".tiff",
        ".psd", ".psb", ".svg", ".tga", ".exr", ".hdr", ".dds", ".qoi",
        ".heic", ".heif", ".avif", ".jxl", ".jp2",
        ".cr2", ".cr3", ".nef", ".arw", ".dng", ".orf", ".rw2", ".raf", ".pef",
        ".pnm", ".ppm", ".pgm", ".pbm", ".pcx", ".xbm", ".xpm", ".cur", ".dds", ".ai", ".eps"
    };

    public static bool IsSupportedImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;
        string ext = Path.GetExtension(path);
        return SupportedExtensions.Contains(ext);
    }

    public static (Bitmap bitmap, int origWidth, int origHeight, string formatInfo) LoadForDisplay(string filePath, int maxEdge = 2400)
    {
        using var magick = new MagickImage(filePath);
        int origW = (int)magick.Width;
        int origH = (int)magick.Height;
        string fmt = magick.Format.ToString();

        if (origW > maxEdge || origH > maxEdge)
        {
            magick.Resize(new MagickGeometry((uint)maxEdge, (uint)maxEdge)
            {
                IgnoreAspectRatio = false
            });
        }

        using var ms = new MemoryStream();
        magick.Write(ms, MagickFormat.Png);
        ms.Position = 0;
        using var temp = new Bitmap(ms);
        return (new Bitmap(temp), origW, origH, fmt);
    }

    public static string ConvertFormat(string inputPath, string targetFormat)
    {
        string dir = Path.GetDirectoryName(inputPath) ?? ".";
        string name = Path.GetFileNameWithoutExtension(inputPath);
        string ext = targetFormat.ToLowerInvariant() switch
        {
            "jpg" or "jpeg" => ".jpg",
            "webp" => ".webp",
            "bmp" => ".bmp",
            "ico" => ".ico",
            _ => ".png"
        };

        string outPath = GetUniquePath(Path.Combine(dir, name + ext));
        using var magick = new MagickImage(inputPath);

        if (ext == ".jpg")
        {
            magick.BackgroundColor = MagickColors.White;
            magick.Alpha(AlphaOption.Remove);
            magick.Quality = 92;
            magick.Write(outPath, MagickFormat.Jpg);
        }
        else if (ext == ".webp")
        {
            magick.Quality = 90;
            magick.Write(outPath, MagickFormat.WebP);
        }
        else if (ext == ".bmp")
        {
            magick.Write(outPath, MagickFormat.Bmp);
        }
        else if (ext == ".ico")
        {
            magick.Resize(256, 256);
            magick.Write(outPath, MagickFormat.Ico);
        }
        else
        {
            magick.Write(outPath, MagickFormat.Png);
        }

        return outPath;
    }

    public static string RotateImage(string inputPath, double degrees)
    {
        string dir = Path.GetDirectoryName(inputPath) ?? ".";
        string name = Path.GetFileNameWithoutExtension(inputPath);
        string ext = Path.GetExtension(inputPath);
        string outPath = GetUniquePath(Path.Combine(dir, $"{name}_rotated{ext}"));

        using var magick = new MagickImage(inputPath);
        magick.Rotate(degrees);
        magick.Write(outPath);
        return outPath;
    }

    public static string ResizeImagePercent(string inputPath, int percent)
    {
        string dir = Path.GetDirectoryName(inputPath) ?? ".";
        string name = Path.GetFileNameWithoutExtension(inputPath);
        string ext = Path.GetExtension(inputPath);
        string outPath = GetUniquePath(Path.Combine(dir, $"{name}_{percent}pct{ext}"));

        using var magick = new MagickImage(inputPath);
        magick.Resize(new Percentage(percent));
        magick.Write(outPath);
        return outPath;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    public static void SetAsWallpaper(string inputPath)
    {
        string tempBmp = Path.Combine(Path.GetTempPath(), "mythumbs_wallpaper.bmp");
        using var magick = new MagickImage(inputPath);
        magick.BackgroundColor = MagickColors.Black;
        magick.Alpha(AlphaOption.Remove);
        magick.Write(tempBmp, MagickFormat.Bmp);

        const int SPI_SETDESKWALLPAPER = 20;
        const int SPIF_UPDATEINIFILE = 0x01;
        const int SPIF_SENDWININICHANGE = 0x02;
        SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, tempBmp, SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
    }

    private static string GetUniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path) ?? ".";
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        int i = 1;
        while (true)
        {
            string candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
            i++;
        }
    }
}
