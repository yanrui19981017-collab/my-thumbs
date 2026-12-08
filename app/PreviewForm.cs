using System.Drawing;
using System.Drawing.Drawing2D;

namespace MyThumbsApp;

public sealed class PreviewForm : Form
{
    private string _currentPath = string.Empty;
    private List<string> _folderImages = new();
    private int _currentIndex = -1;

    private Bitmap? _bitmap;
    private float _zoom = 1.0f;
    private PointF _offset = PointF.Empty;
    private Point _dragStart;
    private bool _dragging;

    private readonly Panel _canvas;
    private readonly Label _infoLabel;

    public PreviewForm()
    {
        Text = "MyThumbs 2K 快速预览";
        Width = 980;
        Height = 700;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(24, 24, 28);
        ForeColor = Color.White;
        KeyPreview = true;
        TopMost = true;

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = Color.FromArgb(36, 36, 42),
            Padding = new Padding(8, 6, 8, 4),
            WrapContents = false
        };

        toolbar.Controls.Add(MakeBtn("◀ 上一张", (_, _) => Navigate(-1)));
        toolbar.Controls.Add(MakeBtn("下一张 ▶", (_, _) => Navigate(1)));
        toolbar.Controls.Add(MakeBtn("📌 置顶贴图 (P)", (_, _) => PinCurrent()));
        toolbar.Controls.Add(MakeBtn("🔍 OCR (O)", async (_, _) => await RunOcrAsync()));
        toolbar.Controls.Add(MakeBtn("📋 复制 (C)", (_, _) => CopyCurrent()));
        toolbar.Controls.Add(MakeBtn("转 PNG", (_, _) => ConvertCurrent("png")));
        toolbar.Controls.Add(MakeBtn("转 JPG", (_, _) => ConvertCurrent("jpg")));
        toolbar.Controls.Add(MakeBtn("转 WebP", (_, _) => ConvertCurrent("webp")));
        toolbar.Controls.Add(MakeBtn("↻ 旋转", (_, _) => RotateCurrent()));
        toolbar.Controls.Add(MakeBtn("🖼️ 壁纸", (_, _) => SetWallpaperCurrent()));

        _infoLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = Color.FromArgb(32, 32, 38),
            ForeColor = Color.Gainsboro,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0),
            Font = new Font("Microsoft YaHei UI", 9f)
        };

        _canvas = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(24, 24, 28)
        };

        _canvas.Paint += Canvas_Paint;
        _canvas.MouseWheel += Canvas_MouseWheel;
        _canvas.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStart = e.Location;
            }
        };
        _canvas.MouseMove += (_, e) =>
        {
            if (_dragging)
            {
                _offset.X += e.X - _dragStart.X;
                _offset.Y += e.Y - _dragStart.Y;
                _dragStart = e.Location;
                _canvas.Invalidate();
            }
        };
        _canvas.MouseUp += (_, _) => _dragging = false;
        _canvas.DoubleClick += (_, _) => ResetView();
        _canvas.Resize += (_, _) => _canvas.Invalidate();

        Controls.Add(_canvas);
        Controls.Add(toolbar);
        Controls.Add(_infoLabel);

        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                Hide();
            }
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up)
            {
                e.Handled = true;
                Navigate(-1);
            }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                Navigate(1);
            }
            else if (e.KeyCode == Keys.P) PinCurrent();
            else if (e.KeyCode == Keys.O) await RunOcrAsync();
            else if (e.KeyCode == Keys.C) CopyCurrent();
        };

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing && Application.OpenForms.Count > 1)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    private static Button MakeBtn(string text, EventHandler onClick)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(55, 55, 65),
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Margin = new Padding(0, 0, 5, 0),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 95);
        btn.Click += onClick;
        return btn;
    }

    public void LoadFile(string filePath)
    {
        _currentPath = filePath;
        RefreshFolderList(filePath);
        _infoLabel.Text = $"正在加载: {Path.GetFileName(filePath)} ...";
        Text = $"{Path.GetFileName(filePath)} - MyThumbs 2K 快速预览";

        try
        {
            var (bmp, w, h, fmt) = ImageHelper.LoadForDisplay(filePath);
            _bitmap?.Dispose();
            _bitmap = bmp;
            long bytes = new FileInfo(filePath).Length;
            string sizeStr = bytes >= 1024 * 1024
                ? $"{bytes / 1024.0 / 1024.0:F2} MB"
                : $"{bytes / 1024.0:F1} KB";
            string idxStr = _folderImages.Count > 1 && _currentIndex >= 0
                ? $"[{_currentIndex + 1}/{_folderImages.Count}]  "
                : "";
            _infoLabel.Text = $"{idxStr}{Path.GetFileName(filePath)}  |  {w} × {h}  |  {fmt}  |  {sizeStr}  |  ←/→ 切图 · 滚轮缩放 · 空格/Esc 关闭";
            ResetView();
        }
        catch (Exception ex)
        {
            _bitmap?.Dispose();
            _bitmap = null;
            _infoLabel.Text = $"无法预览该文件: {ex.Message}";
            _canvas.Invalidate();
        }
    }

    private void RefreshFolderList(string filePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            _folderImages = Directory.GetFiles(dir)
                .Where(ImageHelper.IsSupportedImage)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _currentIndex = _folderImages.FindIndex(f => string.Equals(f, filePath, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            _folderImages.Clear();
            _currentIndex = -1;
        }
    }

    private void Navigate(int delta)
    {
        if (_folderImages.Count <= 1 || _currentIndex < 0) return;
        int next = (_currentIndex + delta + _folderImages.Count) % _folderImages.Count;
        LoadFile(_folderImages[next]);
    }

    public string CurrentPath => _currentPath;

    private void ResetView()
    {
        _zoom = 1.0f;
        _offset = PointF.Empty;
        _canvas.Invalidate();
    }

    private void Canvas_MouseWheel(object? sender, MouseEventArgs e)
    {
        float factor = e.Delta > 0 ? 1.15f : 0.87f;
        _zoom = Math.Clamp(_zoom * factor, 0.1f, 20.0f);
        _canvas.Invalidate();
    }

    private void Canvas_Paint(object? sender, PaintEventArgs e)
    {
        if (_bitmap == null) return;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

        float cw = _canvas.ClientSize.Width;
        float ch = _canvas.ClientSize.Height;
        if (cw <= 0 || ch <= 0) return;

        float baseScale = Math.Min((cw - 24) / _bitmap.Width, (ch - 24) / _bitmap.Height);
        if (baseScale > 1.0f) baseScale = 1.0f;

        float w = _bitmap.Width * baseScale * _zoom;
        float h = _bitmap.Height * baseScale * _zoom;
        float x = (cw - w) / 2f + _offset.X;
        float y = (ch - h) / 2f + _offset.Y;

        e.Graphics.DrawImage(_bitmap, x, y, w, h);
    }

    private void PinCurrent()
    {
        if (_bitmap == null) return;
        var pin = new PinForm(_bitmap, Path.GetFileName(_currentPath));
        pin.Show();
        Hide();
    }

    private void CopyCurrent()
    {
        if (_bitmap == null) return;
        Clipboard.SetImage(_bitmap);
        _infoLabel.Text = "✅ 已将图片复制到剪贴板！";
    }

    private async Task RunOcrAsync()
    {
        if (_bitmap == null) return;
        _infoLabel.Text = "正在调用 Windows 离线 OCR 引擎识别文字...";
        try
        {
            string text = await OcrHelper.RecognizeBitmapAsync(_bitmap);
            if (string.IsNullOrWhiteSpace(text))
            {
                _infoLabel.Text = "未识别到文字。";
                MessageBox.Show(this, "未在图片中识别到文字。", "MyThumbs OCR");
            }
            else
            {
                Clipboard.SetText(text);
                _infoLabel.Text = "✅ OCR 识别成功，文字已复制到剪贴板！";
                MessageBox.Show(this, $"已自动复制到剪贴板：\n\n{text}", "MyThumbs OCR 识别结果");
            }
        }
        catch (Exception ex)
        {
            _infoLabel.Text = "OCR 识别失败。";
            MessageBox.Show(this, ex.Message, "OCR 错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ConvertCurrent(string fmt)
    {
        if (string.IsNullOrEmpty(_currentPath)) return;
        try
        {
            string outPath = ImageHelper.ConvertFormat(_currentPath, fmt);
            _infoLabel.Text = $"✅ 转换成功：{Path.GetFileName(outPath)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "转换失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RotateCurrent()
    {
        if (string.IsNullOrEmpty(_currentPath)) return;
        try
        {
            string outPath = ImageHelper.RotateImage(_currentPath, 90);
            LoadFile(outPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "旋转失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SetWallpaperCurrent()
    {
        if (string.IsNullOrEmpty(_currentPath)) return;
        try
        {
            ImageHelper.SetAsWallpaper(_currentPath);
            _infoLabel.Text = "✅ 已设为桌面壁纸！";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "设置壁纸失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
    }
}
