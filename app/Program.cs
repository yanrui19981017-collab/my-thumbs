using System.Runtime.InteropServices;

namespace MyThumbsApp;

internal static class Program
{
    private static readonly IntPtr HWND_BROADCAST = new(0xffff);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Length >= 2)
        {
            RunCliCommand(args);
            return;
        }

        bool silentStart = args.Length == 1 && args[0].Equals("--silent", StringComparison.OrdinalIgnoreCase);

        using var mutex = new Mutex(true, "MyThumbs2K_Daemon_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            // 已在后台运行时，再次双击快捷方式直接唤出设置界面
            if (!silentStart)
            {
                uint msgId = RegisterWindowMessage(TrayApplicationContext.ShowSettingsMessageName);
                PostMessage(HWND_BROADCAST, msgId, IntPtr.Zero, IntPtr.Zero);
            }
            return;
        }

        Application.Run(new TrayApplicationContext(showSettingsOnStart: !silentStart));
    }

    private static void RunCliCommand(string[] args)
    {
        string cmd = args[0].ToLowerInvariant();
        try
        {
            if (cmd == "preview")
            {
                string file = args[1];
                var form = new PreviewForm();
                form.LoadFile(file);
                Application.Run(form);
            }
            else if (cmd == "pin")
            {
                string file = args[1];
                var (bmp, _, _, _) = ImageHelper.LoadForDisplay(file);
                using (bmp)
                {
                    Application.Run(new PinForm(bmp, Path.GetFileName(file)));
                }
            }
            else if (cmd == "convert" && args.Length >= 3)
            {
                string fmt = args[1];
                string file = args[2];
                string outPath = ImageHelper.ConvertFormat(file, fmt);
                MessageBox.Show($"转换完成！已保存为：\n{outPath}", "MyThumbs 格式转换");
            }
            else if (cmd == "rotate" && args.Length >= 3)
            {
                double deg = double.Parse(args[1]);
                string file = args[2];
                string outPath = ImageHelper.RotateImage(file, deg);
                MessageBox.Show($"旋转完成！已保存为：\n{outPath}", "MyThumbs 旋转图片");
            }
            else if (cmd == "resize" && args.Length >= 3)
            {
                int pct = int.Parse(args[1]);
                string file = args[2];
                string outPath = ImageHelper.ResizeImagePercent(file, pct);
                MessageBox.Show($"缩放完成！已保存为：\n{outPath}", "MyThumbs 缩放图片");
            }
            else if (cmd == "wallpaper")
            {
                ImageHelper.SetAsWallpaper(args[1]);
                MessageBox.Show("已成功设为桌面壁纸！", "MyThumbs 壁纸");
            }
            else if (cmd == "ocr")
            {
                string file = args[1];
                var (bmp, _, _, _) = ImageHelper.LoadForDisplay(file);
                using (bmp)
                {
                    string text = OcrHelper.RecognizeBitmapAsync(bmp).GetAwaiter().GetResult();
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        MessageBox.Show("未在图片中识别到文字。", "MyThumbs OCR");
                    }
                    else
                    {
                        Clipboard.SetText(text);
                        MessageBox.Show($"识别成功（已自动复制到剪贴板）：\n\n{text}", "MyThumbs OCR");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"操作失败：{ex.Message}", "MyThumbs 错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
