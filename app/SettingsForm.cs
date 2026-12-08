using System.Drawing;

namespace MyThumbsApp;

public sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private readonly Func<bool> _isHookActive;
    private readonly Action<string> _onTestPreview;

    private readonly CheckBox _chkSpace;
    private readonly CheckBox _chkDesktopSpace;
    private readonly CheckBox _chkTopMost;
    private readonly CheckBox _chkStartup;

    private readonly CheckedListBox _extList;

    private readonly CheckBox _chkCtxMenu;
    private readonly CheckBox _chkMenuPreview;
    private readonly CheckBox _chkMenuPng;
    private readonly CheckBox _chkMenuJpg;
    private readonly CheckBox _chkMenuWebp;
    private readonly CheckBox _chkMenuRotate;
    private readonly CheckBox _chkMenuResize;
    private readonly CheckBox _chkMenuOcr;
    private readonly CheckBox _chkMenuPin;
    private readonly CheckBox _chkMenuWallpaper;

    private readonly Label _statusLabel;

    public SettingsForm(
        AppSettings settings,
        Action onSettingsChanged,
        Func<bool> isHookActive,
        Action<string> onTestPreview)
    {
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;
        _isHookActive = isHookActive;
        _onTestPreview = onTestPreview;

        Text = "MyThumbs 2K 设置中心 (全功能免费版)";
        Width = 680;
        Height = 520;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(28, 28, 34);
        ForeColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 9.5f);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(14, 8)
        };

        // --- Tab 1: 常规与空格预览 ---
        var tabGeneral = new TabPage("常规与空格预览")
        {
            BackColor = Color.FromArgb(32, 32, 38),
            ForeColor = Color.White,
            Padding = new Padding(18)
        };

        var genFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        genFlow.Controls.Add(MakeHeader("快速预览与系统集成"));
        _chkSpace = MakeCheck("启用【空格键】快速预览（在文件夹选中图片按空格瞬间预览）", _settings.EnableSpacePreview);
        _chkDesktopSpace = MakeCheck("同时支持在【Windows 桌面】选中图片按空格快速预览", _settings.EnableDesktopSpacePreview);
        _chkTopMost = MakeCheck("快速预览窗口始终置顶显示", _settings.PreviewTopMost);
        _chkStartup = MakeCheck("开机自动启动 MyThumbs 2K 后台服务（推荐开启）", _settings.StartWithWindows);

        genFlow.Controls.Add(_chkSpace);
        genFlow.Controls.Add(_chkDesktopSpace);
        genFlow.Controls.Add(_chkTopMost);
        genFlow.Controls.Add(_chkStartup);

        genFlow.Controls.Add(MakeHeader("内置快捷键说明"));
        genFlow.Controls.Add(MakeSubLabel("• 空格键：在文件夹 / 桌面选中图片时瞬间打开或关闭预览"));
        genFlow.Controls.Add(MakeSubLabel("• ← / → 方向键：在预览窗口中切换上一张 / 下一张图片"));
        genFlow.Controls.Add(MakeSubLabel("• Alt + Shift + P：将剪贴板里的截图直接置顶贴在屏幕上"));
        genFlow.Controls.Add(MakeSubLabel("• 预览窗口内按 P（贴图）/ O（OCR 识图）/ C（复制图片）/ Esc（关闭）"));

        var testBtn = MakeAccentButton("📂 选择任意一张图片测试快速预览");
        testBtn.Margin = new Padding(0, 14, 0, 0);
        testBtn.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "选择一张图片测试 MyThumbs 快速预览",
                Filter = "图片与设计稿|*.png;*.jpg;*.jpeg;*.webp;*.psd;*.svg;*.tga;*.exr;*.heic;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _onTestPreview(ofd.FileName);
            }
        };
        genFlow.Controls.Add(testBtn);
        tabGeneral.Controls.Add(genFlow);

        // --- Tab 2: 缩略图格式 ---
        var tabThumbs = new TabPage("资源管理器缩略图")
        {
            BackColor = Color.FromArgb(32, 32, 38),
            ForeColor = Color.White,
            Padding = new Padding(18)
        };

        var thumbTitle = MakeHeader("勾选需要在文件夹中显示缩略图的扩展名（由 Rust 防崩溃扩展渲染）");
        thumbTitle.Dock = DockStyle.Top;

        _extList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(40, 40, 48),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            MultiColumn = true,
            ColumnWidth = 110,
            CheckOnClick = true
        };

        var enabledSet = new HashSet<string>(_settings.EnabledThumbnailExtensions, StringComparer.OrdinalIgnoreCase);
        foreach (string ext in AppSettings.AllThumbnailExtensions)
        {
            _extList.Items.Add(ext, enabledSet.Contains(ext));
        }

        var thumbBtnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            Padding = new Padding(0, 8, 0, 0)
        };

        var btnSelAll = MakeFlatButton("全选");
        btnSelAll.Click += (_, _) => { for (int i = 0; i < _extList.Items.Count; i++) _extList.SetItemChecked(i, true); };
        var btnSelNone = MakeFlatButton("全不选");
        btnSelNone.Click += (_, _) => { for (int i = 0; i < _extList.Items.Count; i++) _extList.SetItemChecked(i, false); };
        var btnClearCache = MakeAccentButton("🧹 清理缩略图缓存并重启资源管理器");
        btnClearCache.Click += (_, _) =>
        {
            SaveAndApply(applyThumbs: true);
            AppSettings.RestartExplorer(clearThumbCache: true);
            MessageBox.Show(this, "已清理缩略图缓存并重启资源管理器！", "MyThumbs 2K");
        };

        thumbBtnPanel.Controls.Add(btnSelAll);
        thumbBtnPanel.Controls.Add(btnSelNone);
        thumbBtnPanel.Controls.Add(btnClearCache);

        tabThumbs.Controls.Add(_extList);
        tabThumbs.Controls.Add(thumbTitle);
        tabThumbs.Controls.Add(thumbBtnPanel);

        // --- Tab 3: 右键工具箱 ---
        var tabMenu = new TabPage("右键图像工具箱")
        {
            BackColor = Color.FromArgb(32, 32, 38),
            ForeColor = Color.White,
            Padding = new Padding(18)
        };

        var menuFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        menuFlow.Controls.Add(MakeHeader("自定义右键菜单「MyThumbs 图像工具箱」子项"));
        _chkCtxMenu = MakeCheck("启用右键折叠菜单「MyThumbs 图像工具箱」", _settings.EnableContextMenu);
        _chkMenuPreview = MakeCheck("  └ 快速预览", _settings.MenuPreview);
        _chkMenuPng = MakeCheck("  └ 转换为 PNG", _settings.MenuConvertPng);
        _chkMenuJpg = MakeCheck("  └ 转换为 JPG", _settings.MenuConvertJpg);
        _chkMenuWebp = MakeCheck("  └ 转换为 WebP", _settings.MenuConvertWebp);
        _chkMenuRotate = MakeCheck("  └ 顺时针旋转 90°", _settings.MenuRotate);
        _chkMenuResize = MakeCheck("  └ 缩放为 50% 尺寸", _settings.MenuResize50);
        _chkMenuOcr = MakeCheck("  └ OCR 提取图片文字", _settings.MenuOcr);
        _chkMenuPin = MakeCheck("  └ 置顶贴图到屏幕", _settings.MenuPin);
        _chkMenuWallpaper = MakeCheck("  └ 设为桌面壁纸", _settings.MenuWallpaper);

        menuFlow.Controls.Add(_chkCtxMenu);
        menuFlow.Controls.Add(_chkMenuPreview);
        menuFlow.Controls.Add(_chkMenuPng);
        menuFlow.Controls.Add(_chkMenuJpg);
        menuFlow.Controls.Add(_chkMenuWebp);
        menuFlow.Controls.Add(_chkMenuRotate);
        menuFlow.Controls.Add(_chkMenuResize);
        menuFlow.Controls.Add(_chkMenuOcr);
        menuFlow.Controls.Add(_chkMenuPin);
        menuFlow.Controls.Add(_chkMenuWallpaper);

        tabMenu.Controls.Add(menuFlow);

        // --- Tab 4: 状态与关于 ---
        var tabStatus = new TabPage("运行状态")
        {
            BackColor = Color.FromArgb(32, 32, 38),
            ForeColor = Color.White,
            Padding = new Padding(18)
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.Gainsboro,
            Font = new Font("Microsoft YaHei UI", 9.5f)
        };
        tabStatus.Controls.Add(_statusLabel);

        tabs.TabPages.Add(tabGeneral);
        tabs.TabPages.Add(tabThumbs);
        tabs.TabPages.Add(tabMenu);
        tabs.TabPages.Add(tabStatus);

        // Bottom Bar
        var bottomBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = Color.FromArgb(24, 24, 28),
            Padding = new Padding(12, 10, 12, 8)
        };

        var btnSaveClose = MakeAccentButton("保存并应用设置");
        btnSaveClose.Click += (_, _) =>
        {
            SaveAndApply(applyThumbs: true);
            MessageBox.Show(this, "设置已保存并立即生效！\n（如果修改了缩略图格式，刷新文件夹或重启资源管理器后生效）", "MyThumbs 2K");
            Hide();
        };

        var btnHide = MakeFlatButton("隐藏到托盘");
        btnHide.Click += (_, _) => Hide();

        bottomBar.Controls.Add(btnSaveClose);
        bottomBar.Controls.Add(btnHide);

        Controls.Add(tabs);
        Controls.Add(bottomBar);

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };

        VisibleChanged += (_, _) =>
        {
            if (Visible) RefreshStatusText();
        };

        RefreshStatusText();
    }

    private void RefreshStatusText()
    {
        bool dllExists = File.Exists(AppSettings.DllPath);
        bool hookOk = _isHookActive();
        _statusLabel.Text =
            "MyThumbs 2K 全功能免费版\n\n" +
            $"• 空格键全局监听状态：{(hookOk ? "✅ 正常运行中" : "❌ 未激活")}\n" +
            $"• 缩略图扩展 DLL 文件：{(dllExists ? "✅ 已就绪" : "❌ 未找到 my_thumbs.dll")}\n" +
            $"• 软件存放目录：{AppSettings.AppDirectory}\n" +
            $"• 配置文件路径：{AppSettings.SettingsPath}\n\n" +
            "提示：关闭本窗口后软件会继续在右下角系统托盘后台运行，双击托盘图标或点击桌面「MyThumbs 2K」快捷方式可随时再次打开设置中心。";
    }

    private void SaveAndApply(bool applyThumbs)
    {
        _settings.EnableSpacePreview = _chkSpace.Checked;
        _settings.EnableDesktopSpacePreview = _chkDesktopSpace.Checked;
        _settings.PreviewTopMost = _chkTopMost.Checked;
        _settings.StartWithWindows = _chkStartup.Checked;

        _settings.EnableContextMenu = _chkCtxMenu.Checked;
        _settings.MenuPreview = _chkMenuPreview.Checked;
        _settings.MenuConvertPng = _chkMenuPng.Checked;
        _settings.MenuConvertJpg = _chkMenuJpg.Checked;
        _settings.MenuConvertWebp = _chkMenuWebp.Checked;
        _settings.MenuRotate = _chkMenuRotate.Checked;
        _settings.MenuResize50 = _chkMenuResize.Checked;
        _settings.MenuOcr = _chkMenuOcr.Checked;
        _settings.MenuPin = _chkMenuPin.Checked;
        _settings.MenuWallpaper = _chkMenuWallpaper.Checked;

        _settings.EnabledThumbnailExtensions.Clear();
        foreach (var item in _extList.CheckedItems)
        {
            if (item?.ToString() is string ext)
                _settings.EnabledThumbnailExtensions.Add(ext);
        }

        _settings.Save();
        _settings.ApplyStartupRegistry();
        _settings.ApplyContextMenuRegistry();
        if (applyThumbs) _settings.ApplyThumbnailRegistry();
        _onSettingsChanged();
    }

    private static Label MakeHeader(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.FromArgb(120, 190, 255),
        Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold),
        Margin = new Padding(0, 6, 0, 8)
    };

    private static Label MakeSubLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.Silver,
        Margin = new Padding(4, 2, 0, 3)
    };

    private static CheckBox MakeCheck(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        AutoSize = true,
        ForeColor = Color.White,
        Margin = new Padding(4, 4, 0, 4)
    };

    private static Button MakeAccentButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0, 120, 215),
            ForeColor = Color.White,
            Padding = new Padding(10, 4, 10, 4),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private static Button MakeFlatButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(55, 55, 65),
            ForeColor = Color.White,
            Padding = new Padding(10, 4, 10, 4),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 95);
        return btn;
    }
}
