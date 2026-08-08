using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace MockPrinter
{
    /// <summary>Renders plain receipt text into a simple monospaced PDF.</summary>
    internal static class ReceiptPdfExporter
    {
        private const string FontFamily = "Consolas";
        private const double FontSize = 10;
        private const double Margin = 40;

        public static void Export(string text, string filePath)
        {
            using var document = new PdfDocument();
            document.Info.Title = "Mock Printer Receipt";

            var font = new XFont(FontFamily, FontSize, XFontStyleEx.Regular);
            double lineHeight = font.GetHeight();

            PdfPage page = document.AddPage();
            XGraphics gfx = XGraphics.FromPdfPage(page);
            double y = Margin;

            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (y + lineHeight > page.Height.Point - Margin)
                {
                    gfx.Dispose();
                    page = document.AddPage();
                    gfx = XGraphics.FromPdfPage(page);
                    y = Margin;
                }

                if (line.Length > 0)
                    gfx.DrawString(line, font, XBrushes.Black, new XPoint(Margin, y), XStringFormats.TopLeft);
                y += lineHeight;
            }

            gfx.Dispose();
            document.Save(filePath);
        }
    }
}
