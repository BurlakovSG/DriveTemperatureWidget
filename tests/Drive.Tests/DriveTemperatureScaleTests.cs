using DriveTemperature.Widget;

namespace DriveTemperature.Tests;

public sealed class DriveTemperatureScaleTests
{
    [Theory]
    [InlineData(40.0, DriveTemperatureBand.Cool, "#2DA44E")]
    [InlineData(59.9, DriveTemperatureBand.Cool, "#2DA44E")]
    [InlineData(60.0, DriveTemperatureBand.Warm, "#E0A100")]
    [InlineData(69.9, DriveTemperatureBand.Warm, "#E0A100")]
    [InlineData(70.0, DriveTemperatureBand.Hot, "#E67E22")]
    [InlineData(79.9, DriveTemperatureBand.Hot, "#E67E22")]
    [InlineData(80.0, DriveTemperatureBand.Critical, "#D93025")]
    [InlineData(95.0, DriveTemperatureBand.Critical, "#D93025")]
    public void Describe_UsesThresholdBands(double temperature, DriveTemperatureBand band, string hexColor)
    {
        var descriptor = DriveTemperatureScale.Describe(temperature);

        Assert.Equal(band, descriptor.Band);
        Assert.Equal(hexColor, descriptor.HexColor);
        Assert.NotEmpty(descriptor.StatusLabel);
    }

    [Fact]
    public void BandCount_HasFourDistinctColors()
    {
        var colors = new[]
        {
            DriveTemperatureScale.CoolHexColor,
            DriveTemperatureScale.WarmHexColor,
            DriveTemperatureScale.HotHexColor,
            DriveTemperatureScale.CriticalHexColor,
        };

        Assert.Equal(4, colors.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData("Samsung SSD 980 PRO 1TB", "980 PRO 1TB")]
    [InlineData("Samsung SSD 970 EVO Plus 2TB", "970 EVO Plus 2TB")]
    [InlineData("Kingston SA2000M8500G", "SA2000M8500G")]
    [InlineData("WD_BLACK SN850X 1000GB", "WD_BLACK SN850X 1000GB")]
    [InlineData("", "Накопитель")]
    [InlineData(null, "Накопитель")]
    public void Shorten_RemovesVendorAndSsdPrefixes(string? name, string expected)
    {
        Assert.Equal(expected, DriveNameFormatter.Shorten(name));
    }
}
