using System.Drawing;
using System.Drawing.Drawing2D;

namespace MyThumbsApp;

public sealed class PinForm : Form
{
    private readonly Bitmap _image;
    private Point _dragStart;
    private bool _dragging;

    public PinForm(Bitmap image, string title = "置顶贴图")
    {
        _image = new Bitmap(image);
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(30, 30, 30);

        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        int maxW = (int)(screen.Width * 0.6);
        int maxH = (int)(screen.Height * 0.6);
        double scale = Math.Min(1.0, Math.Min((double)maxW / _image.Width, (double)maxH / _image.Height));
        Width = Math.Max(80, (int)(_image.Width * scale));
        Height = Math.Max(80, (int)(_image.Height * scale));
        StartPosition = FormStartPosition.CenterScreen;

        var menu = new ContextMenuStrip();
        menu.Items.Add("复制图片", null, (_, _) => Clipboard.SetImage(_image));
        menu.Items.Add("OCR 提取文字", null, async (_, _) => await RunOcrAsync());
        menu.Items.Add("还原 100% 大小", null, (_, _) =>
        {
            Width = _image.Width;
            Height = _image.Height;
            Invalidate();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("关闭贴图 (Esc / 双击)", null, (_, _) => Close());
        ContextMenuStrip = menu;

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStart = e.Location;
            }
        };

        MouseMove += (_, e) =>
        {
            if (_dragging)
            {
                Left += e.X - _dragStart.X;
                Top += e.Y - _dragStart.Y;
            }
        };

        MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                _dragging = false;
        };

        DoubleClick += (_, _) => Close();

        MouseWheel += (_, e) =>
        {
            if ((ModifierKeys & Keys.Control) == Keys.Control)
            {
                double delta = e.Delta > 0 ? 0.1 : -0.1;
                Opacity = Math.Clamp(Opacity + delta, 0.2, 1.0);
                return;
            }

            double factor = e.Delta > 0 ? 1.1 : 0.9;
            int nw = Math.Clamp((int)(Width * factor), 60, 3840);
            int nh = Math.Clamp((int)(Height * factor), 60, 2160);
            Width = nw;
            Height = nh;
            Invalidate();
        };

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
    }

    private async Task RunOcrAsync()
    {
        try
        {
            string text = await OcrHelper.RecognizeBitmapAsync(_image);
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show(this, "未在图片中识别到文字。", "MyThumbs OCR");
            }
            else
            {
                Clipboard.SetText(text);
                MessageBox.Show(this, $"已复制到剪贴板：\n\n{text}", "MyThumbs OCR 识别成功");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "OCR 失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(_image, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        using var pen = new Pen(Color.FromArgb(180, 0, 120, 215), 2);
        e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _image.Dispose();
        base.Dispose(disposing);
    }
}
