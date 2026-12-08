using System.Drawing;
using System.Runtime.InteropServices;

namespace MyThumbsApp;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly SpacebarHook _spaceHook;
    private readonly HotkeyWindow _hotkeyWindow;
    private readonly PreviewForm _previewForm;

    public TrayApplicationContext()
    {
        _previewForm = new PreviewForm();
        // Force handle creation so BeginInvoke works immediately
        _ = _previewForm.Handle;

        var menu = new ContextMenuStrip();
        menu.Items.Add("MyThumbs 2K 后台服务运行中 (空格键快速预览)").Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("📌 置顶剪贴板截图 (Alt+Shift+P)", null, (_, _) => PinClipboardImage());
        menu.Items.Add("🔍 OCR 识别剪贴板图片", null, async (_, _) => await OcrClipboardImageAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出 MyThumbs", null, (_, _) => ExitThread());

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "MyThumbs 2K - 空格预览 / 贴图 / OCR",
            ContextMenuStrip = menu,
            Visible = true
        };

        _spaceHook = new SpacebarHook(OnExplorerSpacePressed);
        _hotkeyWindow = new HotkeyWindow(PinClipboardImage);
    }

    private bool OnExplorerSpacePressed()
    {
        string? selected = ExplorerHelper.GetSelectedExplorerFile();
        if (string.IsNullOrEmpty(selected) || !ImageHelper.IsSupportedImage(selected))
            return false;

        _previewForm.BeginInvoke(() =>
        {
            if (_previewForm.Visible && string.Equals(_previewForm.CurrentPath, selected, StringComparison.OrdinalIgnoreCase))
            {
                _previewForm.Hide();
            }
            else
            {
                _previewForm.LoadFile(selected);
                _previewForm.Show();
                _previewForm.Activate();
            }
        });

        return true;
    }

    private void PinClipboardImage()
    {
        if (Clipboard.ContainsImage())
        {
            var img = Clipboard.GetImage();
            if (img != null)
            {
                using var bmp = new Bitmap(img);
                var pin = new PinForm(bmp, "剪贴板贴图");
                pin.Show();
                return;
            }
        }
        _trayIcon.ShowBalloonTip(2000, "MyThumbs 贴图", "剪贴板里当前没有图片，请先截图（如 Alt+A 或 Win+Shift+S）。", ToolTipIcon.Info);
    }

    private async Task OcrClipboardImageAsync()
    {
        if (!Clipboard.ContainsImage())
        {
            _trayIcon.ShowBalloonTip(2000, "MyThumbs OCR", "剪贴板里没有图片。", ToolTipIcon.Info);
            return;
        }
        var img = Clipboard.GetImage();
        if (img == null) return;
        using var bmp = new Bitmap(img);
        try
        {
            string text = await OcrHelper.RecognizeBitmapAsync(bmp);
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show("未在剪贴板图片中识别到文字。", "MyThumbs OCR");
            }
            else
            {
                Clipboard.SetText(text);
                MessageBox.Show($"已复制到剪贴板：

{text}", "MyThumbs OCR 识别成功");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "OCR 失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void ExitThreadCore()
    {
        _spaceHook.Dispose();
        _hotkeyWindow.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _previewForm.Dispose();
        base.ExitThreadCore();
    }

    private sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_P = 0x50;

        private readonly Action _onHotkey;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public HotkeyWindow(Action onHotkey)
        {
            _onHotkey = onHotkey;
            CreateHandle(new CreateParams());
            RegisterHotKey(Handle, HOTKEY_ID, MOD_ALT | MOD_SHIFT, VK_P);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                _onHotkey();
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterHotKey(Handle, HOTKEY_ID);
            DestroyHandle();
        }
    }
}
