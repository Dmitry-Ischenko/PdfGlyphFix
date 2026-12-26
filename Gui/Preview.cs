using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace PdfGlyphFix.Gui
{
    internal static class Preview
    {
        internal static async Task<Bitmap> Render(string input, Occurrence hit)
        {
            using (var file = File.OpenRead(input))
            using (var source = file.AsRandomAccessStream())
            using (var result = new InMemoryRandomAccessStream())
            {
                var pdf = await PdfDocument.LoadFromStreamAsync(source);
                using (var page = pdf.GetPage((uint)hit.Page))
                {
                    var rect = hit.Box;
                    double w = page.Size.Width, h = page.Size.Height;
                    double cw = Math.Min(w, Math.Max(150, rect.Height * h * 27));
                    double ch = Math.Min(h, cw / 4);
                    double left = Math.Max(0, Math.Min(w - cw, (rect.X + rect.Width / 2) * w - cw / 2));
                    double top = Math.Max(0, Math.Min(h - ch, (rect.Y + rect.Height / 2) * h - ch / 2));
                    var options = new PdfPageRenderOptions
                    {
                        SourceRect = new Windows.Foundation.Rect(left, top, cw, ch),
                        DestinationWidth = 1200, DestinationHeight = 300
                    };
                    await page.RenderToStreamAsync(result, options);
                    result.Seek(0);
                    using (var stream = result.AsStreamForRead())
                    using (var image = Image.FromStream(stream))
                    {
                        var bitmap = new Bitmap(image);
                        using (var g = Graphics.FromImage(bitmap))
                        using (var pen = new Pen(Color.OrangeRed, 3))
                        using (var fill = new SolidBrush(Color.FromArgb(48, Color.Gold)))
                        {
                            var mark = new RectangleF((float)((rect.X * w - left) * bitmap.Width / cw),
                                (float)((rect.Y * h - top) * bitmap.Height / ch),
                                (float)(rect.Width * w * bitmap.Width / cw),
                                (float)(rect.Height * h * bitmap.Height / ch));
                            mark.Inflate(3, 3);
                            g.FillRectangle(fill, mark);
                            g.DrawRectangle(pen, mark.X, mark.Y, mark.Width, mark.Height);
                        }
                        return bitmap;
                    }
                }
            }
        }
    }
}
