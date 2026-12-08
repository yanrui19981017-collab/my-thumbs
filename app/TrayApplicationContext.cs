using System.Drawing;
using System.Runtime.InteropServices;

namespace MyThumbsApp;

public sealed class TrayApplicationContext : ApplicationContext
{
    public const string ShowSettingsMessageName = "MYTHUMBS2K_SHOW_SETTINGS_MSG";

    private readonly AppSettings _settings;
    private readonly NotifyIcon _trayIcon;
    private readonly SpacebarHook _spaceHook;
    private readonly MessageWindow _msgWindow;
    private readonly PreviewForm _previewForm;
    private readonly SettingsForm _settingsForm;

    public TrayApplicationContext(bool showSettingsOnStart)
    {
        _settings = AppSettings.Load();
        _previewForm = new PreviewForm { TopMost = _settings.PreviewTopMost };
        _ = _previewForm.Handle;

        _spaceHook = new SpacebarHook(OnSpacePressedFromHook);

        _settingsForm = new SettingsForm(
            _settings,
            OnSettingsChanged,
            () => _spaceHook.IsActive,
            OpenPreviewFile);
        _ = _settingsForm.Handle;

        var menu = new ContextMenuStrip();
        menu.Items.Add("⚙️ 打开 MyThumbs 2K 设置中心", null, (_, _) => ShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("📌 置顶剪贴板截图 (Alt+Shift+P)", null, (_, _) => PinClipboardImage());
        menu.Items.Add("🔍 OCR 识别剪贴板图片", null, async (_, _) => await OcrClipboardImageAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出 MyThumbs 2K", null, (_, _) => ExitThread());

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "MyThumbs 2K - 双击打开设置 / 空格快速预览",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ShowSettings();

        _msgWindow = new MessageWindow(PinClipboardImage, ShowSettings);

        if (showSettingsOnStart)
        {
            ShowSettings();
        }
    }

    private void OnSettingsChanged()
    {
        _previewForm.TopMost = _settings.PreviewTopMost;
    }

    private void ShowSettings()
    {
        if (!_settingsForm.Visible)
        {
            _settingsForm.Show();
        }
        if (_settingsForm.WindowState == FormWindowState.Minimized)
        {
            _settingsForm.WindowState = FormWindowState.Normal;
        }
        _settingsForm.Activate();
        _settingsForm.BringToFront();
    }

    private void OpenPreviewFile(string path)
    {
        _previewForm.TopMost = _settings.PreviewTopMost;
        _previewForm.LoadFile(path);
        _previewForm.Show();
        _previewForm.Activate();
    }

    private void OnSpacePressedFromHook()
    {
        if (!_settings.EnableSpacePreview) return;

        // 投递到 UI 线程执行 COM 查询，避免阻塞底层键盘钩子
        _previewForm.BeginInvoke(() =>
        {
            // 如果预览窗本身正在前台，预览窗自己的 KeyDown 会负责关闭
            if (_previewForm.Visible && Form.ActiveForm == _previewForm)
                return;

            string? selected = ExplorerHelper.GetSelectedFile(_settings.EnableDesktopSpacePreview);
            if (string.IsNullOrEmpty(selected) || !ImageHelper.IsSupportedImage(selected))
                return;

            if (_previewForm.Visible && string.Equals(_previewForm.CurrentPath, selected, StringComparison.OrdinalIgnoreCase))
            {
                _previewForm.Hide();
            }
            else
            {
                OpenPreviewFile(selected);
            }
        });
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
                MessageBox.Show($"已复制到剪贴板：\n\n{text}", "MyThumbs OCR 识别成功");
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
        _msgWindow.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _previewForm.Dispose();
        _settingsForm.Dispose();
        base.ExitThreadCore();
    }

    private sealed class MessageWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_P = 0x50;

        private readonly uint _showSettingsMsgId;
        private readonly Action _onHotkey;
        private readonly Action _onShowSettings;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string lpString);

        public MessageWindow(Action onHotkey, Action onShowSettings)
        {
            _onHotkey = onHotkey;
            _onShowSettings = onShowSettings;
            _showSettingsMsgId = RegisterWindowMessage(ShowSettingsMessageName);
            CreateHandle(new CreateParams());
            RegisterHotKey(Handle, HOTKEY_ID, MOD_ALT | MOD_SHIFT, VK_P);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                _onHotkey();
            }
            else if (m.Msg == _showSettingsMsgId)
            {
                _onShowSettings();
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
