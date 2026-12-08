using System.Drawing;
using System.Drawing.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace MyThumbsApp;

public static class OcrHelper
{
    public static async Task<string> RecognizeBitmapAsync(Bitmap bitmap)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null)
        {
            var langs = OcrEngine.AvailableRecognizerLanguages;
            if (langs.Count > 0)
            {
                engine = OcrEngine.TryCreateFromLanguage(langs[0]);
            }
        }

        if (engine == null)
        {
            throw new InvalidOperationException("未找到 Windows 系统 OCR 语言包，请在 Windows 设置 -> 时间和语言 中安装中文或英文语言包。");
        }

        uint maxDim = OcrEngine.MaxImageDimension;
        Bitmap working = bitmap;
        bool disposeWorking = false;

        if (bitmap.Width > maxDim || bitmap.Height > maxDim)
        {
            double scale = Math.Min((double)maxDim / bitmap.Width, (double)maxDim / bitmap.Height);
            int nw = Math.Max(1, (int)(bitmap.Width * scale));
            int nh = Math.Max(1, (int)(bitmap.Height * scale));
            working = new Bitmap(bitmap, new Size(nw, nh));
            disposeWorking = true;
        }

        try
        {
            using var ms = new MemoryStream();
            working.Save(ms, ImageFormat.Png);
            byte[] pngBytes = ms.ToArray();

            using var ras = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(ras.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(pngBytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            ras.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(ras);
            using var softwareBitmap = await decoder.GetSoftwareBitmapAsync();
            var result = await engine.RecognizeAsync(softwareBitmap);

            var lines = result.Lines.Select(l => l.Text);
            return string.Join(Environment.NewLine, lines);
        }
        finally
        {
            if (disposeWorking)
            {
                working.Dispose();
            }
        }
    }
}
