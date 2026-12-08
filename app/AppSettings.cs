using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

namespace MyThumbsApp;

public sealed class AppSettings
{
    public const string Clsid = "{8A4F9C21-6B3D-4E1A-9F82-123456789ABC}";
    public const string ThumbExtGuid = "{e357fccd-a995-4576-b01f-234630154e96}";

    public static readonly string[] AllThumbnailExtensions =
    {
        ".psd", ".tga", ".exr", ".hdr", ".dds", ".qoi",
        ".webp", ".tif", ".tiff", ".pnm", ".ppm", ".pgm", ".pbm", ".ff"
    };

    public bool EnableSpacePreview { get; set; } = true;
    public bool EnableDesktopSpacePreview { get; set; } = true;
    public bool PreviewTopMost { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public bool EnableContextMenu { get; set; } = true;

    public bool MenuPreview { get; set; } = true;
    public bool MenuConvertPng { get; set; } = true;
    public bool MenuConvertJpg { get; set; } = true;
    public bool MenuConvertWebp { get; set; } = true;
    public bool MenuRotate { get; set; } = true;
    public bool MenuResize50 { get; set; } = true;
    public bool MenuOcr { get; set; } = true;
    public bool MenuPin { get; set; } = true;
    public bool MenuWallpaper { get; set; } = true;

    public List<string> EnabledThumbnailExtensions { get; set; } = new(AllThumbnailExtensions);

    public static string AppDirectory => AppContext.BaseDirectory;
    public static string ExePath => Path.Combine(AppDirectory, "MyThumbsApp.exe");
    public static string DllPath => Path.Combine(AppDirectory, "my_thumbs.dll");
    public static string SettingsPath => Path.Combine(AppDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // Fallback to default
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, opts));
        }
        catch
        {
            // Ignore write errors
        }
    }

    public void ApplyStartupRegistry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key == null) return;
        if (StartWithWindows)
        {
            key.SetValue("MyThumbs2K", $"\"{ExePath}\"");
        }
        else
        {
            key.DeleteValue("MyThumbs2K", false);
        }
    }

    public void ApplyContextMenuRegistry()
    {
        const string menuRoot = @"Software\Classes\*\shell\MyThumbsToolkit";
        Registry.CurrentUser.DeleteSubKeyTree(menuRoot, false);

        if (!EnableContextMenu) return;

        using var root = Registry.CurrentUser.CreateSubKey(menuRoot);
        root.SetValue("MUIVerb", "MyThumbs 图像工具箱");
        root.SetValue("SubCommands", "");
        root.SetValue("Icon", $"\"{ExePath}\",0");

        void AddItem(string id, string label, string args)
        {
            using var sub = Registry.CurrentUser.CreateSubKey($@"{menuRoot}\shell\{id}");
            sub.SetValue("", label);
            using var cmd = Registry.CurrentUser.CreateSubKey($@"{menuRoot}\shell\{id}\command");
            cmd.SetValue("", $"\"{ExePath}\" {args}");
        }

        if (MenuPreview) AddItem("01_preview", "快速预览", "preview \"%1\"");
        if (MenuConvertPng) AddItem("02_topng", "转换为 PNG", "convert png \"%1\"");
        if (MenuConvertJpg) AddItem("03_tojpg", "转换为 JPG", "convert jpg \"%1\"");
        if (MenuConvertWebp) AddItem("04_towebp", "转换为 WebP", "convert webp \"%1\"");
        if (MenuRotate) AddItem("05_rotate", "顺时针旋转 90°", "rotate 90 \"%1\"");
        if (MenuResize50) AddItem("06_resize50", "缩放为 50% 尺寸", "resize 50 \"%1\"");
        if (MenuOcr) AddItem("07_ocr", "OCR 提取图片文字", "ocr \"%1\"");
        if (MenuPin) AddItem("08_pin", "置顶贴图到屏幕", "pin \"%1\"");
        if (MenuWallpaper) AddItem("09_wallpaper", "设为桌面壁纸", "wallpaper \"%1\"");
    }

    public void ApplyThumbnailRegistry()
    {
        if (File.Exists(DllPath))
        {
            using var clsidKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\CLSID\{Clsid}");
            clsidKey.SetValue("", "MyThumbs Shell Extension");
            using var inproc = Registry.CurrentUser.CreateSubKey($@"Software\Classes\CLSID\{Clsid}\InprocServer32");
            inproc.SetValue("", DllPath);
            inproc.SetValue("ThreadingModel", "Apartment");
        }

        var enabledSet = new HashSet<string>(EnabledThumbnailExtensions, StringComparer.OrdinalIgnoreCase);
        foreach (string ext in AllThumbnailExtensions)
        {
            string regPath = $@"Software\Classes\{ext}\ShellEx\{ThumbExtGuid}";
            if (enabledSet.Contains(ext))
            {
                using var extKey = Registry.CurrentUser.CreateSubKey(regPath);
                extKey.SetValue("", Clsid);
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree(regPath, false);
            }
        }
    }

    public static void RestartExplorer(bool clearThumbCache)
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                try { p.Kill(); } catch { }
            }
            Thread.Sleep(1200);

            if (clearThumbCache)
            {
                string cacheDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Microsoft\Windows\Explorer");
                if (Directory.Exists(cacheDir))
                {
                    foreach (string file in Directory.GetFiles(cacheDir, "thumbcache_*.db"))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }

            Process.Start("explorer.exe");
        }
        catch
        {
            // Ignore
        }
    }
}
