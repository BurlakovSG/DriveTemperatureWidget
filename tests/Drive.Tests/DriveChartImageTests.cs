using System.Drawing;
using System.IO;
using DriveTemperature.Widget;

namespace DriveTemperature.Tests;

public sealed class DriveChartImageTests
{
    [Theory]
    [InlineData(40.0, "#2DA44E")]
    [InlineData(59.0, "#2DA44E")]
    [InlineData(61.0, "#E0A100")]
    [InlineData(69.0, "#E0A100")]
    [InlineData(71.0, "#E67E22")]
    [InlineData(79.0, "#E67E22")]
    [InlineData(81.0, "#D93025")]
    [InlineData(95.0, "#D93025")]
    public void ColorForTemperature_UsesThresholdBands(double temperature, string expected)
    {
        Assert.Equal(expected, DriveChartImage.ColorForTemperature(temperature));
    }

    [Fact]
    public void ColorForTemperature_TransitionsSmoothlyAroundThresholds()
    {
        var warmBelow = DriveChartImage.ColorForTemperature(59.5);
        var warmAt = DriveChartImage.ColorForTemperature(60.0);
        Assert.NotEqual("#2DA44E", warmBelow);
        Assert.NotEqual("#E0A100", warmBelow);
        Assert.NotEqual(warmBelow, warmAt);
        Assert.Equal("#E0A100", DriveChartImage.ColorForTemperature(61.0));

        var hotAt = DriveChartImage.ColorForTemperature(70.0);
        Assert.NotEqual("#E0A100", hotAt);
        Assert.NotEqual("#E67E22", hotAt);
        Assert.Equal("#E67E22", DriveChartImage.ColorForTemperature(71.0));

        var criticalAt = DriveChartImage.ColorForTemperature(80.0);
        Assert.NotEqual("#E67E22", criticalAt);
        Assert.NotEqual("#D93025", criticalAt);
        Assert.Equal("#D93025", DriveChartImage.ColorForTemperature(81.0));
    }

    [Fact]
    public void BuildMediumDataUri_ProducesScaledPngWithScaleLabels()
    {
        var uri = DriveChartImage.BuildMediumDataUri(new[] { 50.0, 60.0, 75.0, 85.0 }, 85.0);

        Assert.StartsWith("data:image/png;base64,", uri);
        using var bitmap = DecodePng(uri);
        Assert.Equal(DriveChartImage.MediumWidth * DriveChartImage.RenderScale, bitmap.Width);
        Assert.Equal(DriveChartImage.MediumHeight * DriveChartImage.RenderScale, bitmap.Height);
        Assert.True(CountLabelPixels(uri, DriveChartImage.MediumWidth, DriveChartImage.MediumHeight) > 50);
        Assert.True(HasPngColor(uri, "#2DA44E"));
        Assert.True(HasPngColor(uri, "#E0A100"));
        Assert.True(HasPngColor(uri, "#E67E22"));
        Assert.True(HasPngColor(uri, "#D93025"));
    }

    [Fact]
    public void BuildSmallDataUri_ProducesFullWidthPngWithoutScaleLabels()
    {
        var uri = DriveChartImage.BuildSmallDataUri(new[] { 50.0, 60.0, 75.0 }, 75.0);

        using var bitmap = DecodePng(uri);
        Assert.Equal(DriveChartImage.SmallWidth * DriveChartImage.RenderScale, bitmap.Width);
        Assert.Equal(DriveChartImage.SmallHeight * DriveChartImage.RenderScale, bitmap.Height);
        Assert.Equal(0, CountLabelPixels(uri, DriveChartImage.SmallWidth, DriveChartImage.SmallHeight));
        Assert.True(HasPngColor(uri, "#2DA44E"));
        Assert.True(HasPngColor(uri, "#E0A100"));
        Assert.True(HasPngColor(uri, "#E67E22"));
    }

    [Fact]
    public void BuildLargeDataUri_ProducesFullWidthPngWithScaleLabels()
    {
        var uri = DriveChartImage.BuildLargeDataUri(new[] { 50.0, 60.0, 75.0 }, 75.0);

        using var bitmap = DecodePng(uri);
        Assert.Equal(DriveChartImage.LargeWidth * DriveChartImage.RenderScale, bitmap.Width);
        Assert.Equal(DriveChartImage.LargeHeight * DriveChartImage.RenderScale, bitmap.Height);
        Assert.True(CountLabelPixels(uri, DriveChartImage.LargeWidth, DriveChartImage.LargeHeight) > 50);
    }

    [Fact]
    public void BuildMediumDataUri_WithoutHistory_UsesCurrentTemperature()
    {
        var uri = DriveChartImage.BuildMediumDataUri(null, 62.0);

        Assert.StartsWith("data:image/png;base64,", uri);
        Assert.True(HasPngColor(uri, "#E0A100"));
    }

    [Fact]
    public void BuildMediumDataUri_IgnoresNonFiniteHistoryValues()
    {
        var uri = DriveChartImage.BuildMediumDataUri(
            new[] { double.NaN, 55.0, double.PositiveInfinity, 58.0 },
            58.0);

        Assert.True(HasPngColor(uri, "#2DA44E"));
    }

    [Fact]
    public void ScaleLegendImage_ContainsAllBandsAndHighlightsByBand()
    {
        var cool = DriveScaleLegendImage.BuildDataUri(DriveTemperatureBand.Cool);
        var critical = DriveScaleLegendImage.BuildDataUri(DriveTemperatureBand.Critical);

        Assert.StartsWith("data:image/png;base64,", cool);
        using var bitmap = DecodePng(cool);
        Assert.Equal(DriveScaleLegendImage.Width, bitmap.Width);
        Assert.Equal(DriveScaleLegendImage.Height, bitmap.Height);
        Assert.True(HasPngColor(cool, "#2DA44E"));
        Assert.True(HasPngColor(cool, "#E0A100"));
        Assert.True(HasPngColor(cool, "#E67E22"));
        Assert.True(HasPngColor(cool, "#D93025"));
        Assert.NotEqual(cool, critical);
    }

    private static int CountLabelPixels(string dataUri, int width, int height)
    {
        using var bitmap = DecodePng(dataUri);
        var scale = DriveChartImage.RenderScale;
        var count = 0;
        for (var y = 0; y < height * scale; y++)
        {
            for (var x = 200 * scale; x < width * scale; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 120 &&
                    Math.Abs(pixel.R - 0x7A) <= 20 &&
                    Math.Abs(pixel.G - 0x7A) <= 20 &&
                    Math.Abs(pixel.B - 0x7A) <= 20)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Bitmap DecodePng(string dataUri)
    {
        const string prefix = "data:image/png;base64,";
        Assert.StartsWith(prefix, dataUri);
        var bytes = Convert.FromBase64String(dataUri.Substring(prefix.Length));
        using var stream = new MemoryStream(bytes);
        using var loaded = new Bitmap(stream);
        return new Bitmap(loaded);
    }

    private static bool HasPngColor(string dataUri, string hexColor)
    {
        using var bitmap = DecodePng(dataUri);
        var target = ColorTranslator.FromHtml(hexColor);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 200 &&
                    Math.Abs(pixel.R - target.R) <= 8 &&
                    Math.Abs(pixel.G - target.G) <= 8 &&
                    Math.Abs(pixel.B - target.B) <= 8)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
