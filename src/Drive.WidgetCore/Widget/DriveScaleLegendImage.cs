using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;

namespace DriveTemperature.Widget;

public static class DriveScaleLegendImage
{
    public const int Width = 268;
    public const int Height = 32;

    private const float CellGap = 4f;
    private const float CornerRadius = 6f;

    public static string BuildDataUri(DriveTemperatureBand activeBand)
    {
        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using var labelFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var rangeFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var rangeBrush = new SolidBrush(Color.FromArgb(255, 0x7A, 0x7A, 0x7A));
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.NoWrap,
        };

        var cellWidth = (Width - CellGap * 3f) / 4f;
        var cells = BuildCells();
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var x = i * (cellWidth + CellGap);
            var color = ColorTranslator.FromHtml(cell.HexColor);

            if (cell.Band == activeBand)
            {
                using var backgroundPath = CreateRoundedRectangle(x, 0f, cellWidth, Height, CornerRadius);
                using var backgroundBrush = new SolidBrush(Color.FromArgb(34, color));
                graphics.FillPath(backgroundBrush, backgroundPath);
            }

            using var labelBrush = new SolidBrush(color);
            graphics.DrawString(
                cell.Label,
                labelFont,
                labelBrush,
                new RectangleF(x, 1f, cellWidth, 15f),
                format);
            graphics.DrawString(
                cell.Range,
                rangeFont,
                rangeBrush,
                new RectangleF(x, 16f, cellWidth, 14f),
                format);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return "data:image/png;base64," + Convert.ToBase64String(stream.ToArray());
    }

    private static List<(DriveTemperatureBand Band, string Label, string Range, string HexColor)> BuildCells() =>
    [
        (
            DriveTemperatureBand.Cool,
            "НОРМА",
            $"до {FormatThreshold(DriveTemperatureScale.WarmThresholdC - 1d)} °C",
            DriveTemperatureScale.CoolHexColor),
        (
            DriveTemperatureBand.Warm,
            "ТЕПЛО",
            $"{FormatThreshold(DriveTemperatureScale.WarmThresholdC)}–{FormatThreshold(DriveTemperatureScale.HotThresholdC - 1d)} °C",
            DriveTemperatureScale.WarmHexColor),
        (
            DriveTemperatureBand.Hot,
            "ГОРЯЧО",
            $"{FormatThreshold(DriveTemperatureScale.HotThresholdC)}–{FormatThreshold(DriveTemperatureScale.CriticalThresholdC - 1d)} °C",
            DriveTemperatureScale.HotHexColor),
        (
            DriveTemperatureBand.Critical,
            "КРИТИЧНО",
            $"от {FormatThreshold(DriveTemperatureScale.CriticalThresholdC)} °C",
            DriveTemperatureScale.CriticalHexColor),
    ];

    private static string FormatThreshold(double value) =>
        value.ToString("0.#", CultureInfo.InvariantCulture);

    private static GraphicsPath CreateRoundedRectangle(float x, float y, float width, float height, float radius)
    {
        var diameter = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(x, y, diameter, diameter, 180f, 90f);
        path.AddArc(x + width - diameter, y, diameter, diameter, 270f, 90f);
        path.AddArc(x + width - diameter, y + height - diameter, diameter, diameter, 0f, 90f);
        path.AddArc(x, y + height - diameter, diameter, diameter, 90f, 90f);
        path.CloseFigure();
        return path;
    }
}
