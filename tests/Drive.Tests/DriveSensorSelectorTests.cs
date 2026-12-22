using DriveTemperature.Widget;
using HardwareMonitorService.Core;

namespace DriveTemperature.Tests;

public sealed class DriveSensorSelectorTests
{
    private static SensorReading Sensor(
        string hardware,
        string type,
        string name,
        double? value,
        int index = 0,
        string hardwareType = "Storage") =>
        new()
        {
            HardwareType = hardwareType,
            HardwareName = hardware,
            SensorType = type,
            Name = name,
            Index = index,
            Value = value,
        };

    [Fact]
    public void SelectDrives_UsesCompositeTemperatureAndThresholds()
    {
        var sensors = new[]
        {
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Temperature", "Temperature #1", 53.85, 1),
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Temperature", "Composite Temperature", 54.4, 0),
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Temperature", "Warning Temperature", 81, 10),
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Temperature", "Critical Temperature", 84, 11),
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Composite Temperature", 48, 0),
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Warning Temperature", 81, 10),
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Critical Temperature", 84, 11),
        };

        var drives = DriveSensorSelector.SelectDrives(sensors);

        Assert.Equal(2, drives.Count);
        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", drives[0].Name);
        Assert.Equal(54.4, drives[0].TemperatureC);
        Assert.Equal(81.0, drives[0].WarningThresholdC);
        Assert.Equal(84.0, drives[0].CriticalThresholdC);
        Assert.Equal("970 EVO Plus 2TB", drives[0].ShortName);

        var second = drives[1];
        Assert.Equal("Samsung SSD 980 PRO 1TB", second.Name);
        Assert.Equal(48.0, second.TemperatureC);
        Assert.Equal("980 PRO 1TB", second.ShortName);
    }

    [Fact]
    public void SelectDrives_WithoutComposite_FallsBackToRegularTemperature()
    {
        var sensors = new[]
        {
            Sensor("NVMe Disk", "Temperature", "Temperature #1", 61.0, 1),
            Sensor("NVMe Disk", "Temperature", "Warning Temperature", 80, 10),
            Sensor("NVMe Disk", "Level", "Life", 100, 20),
        };

        var drives = DriveSensorSelector.SelectDrives(sensors);

        Assert.Single(drives);
        Assert.Equal(61.0, drives[0].TemperatureC);
        Assert.Equal(80.0, drives[0].WarningThresholdC);
        Assert.Null(drives[0].CriticalThresholdC);
    }

    [Fact]
    public void SelectDrives_ReadsUsageLifeHoursAndActivity()
    {
        var sensors = new[]
        {
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Composite Temperature", 48, 0),
            Sensor("Samsung SSD 980 PRO 1TB", "Load", "Used Space", 25.16, 30),
            Sensor("Samsung SSD 980 PRO 1TB", "Level", "Life", 96, 20),
            Sensor("Samsung SSD 980 PRO 1TB", "Factor", "Power On Hours", 6188, 24),
            Sensor("Samsung SSD 980 PRO 1TB", "Load", "Total Activity", 1.82, 53),
        };

        var drive = Assert.Single(DriveSensorSelector.SelectDrives(sensors));

        Assert.Equal(25.16, drive.UsedSpacePercent);
        Assert.Equal(96, drive.LifePercent);
        Assert.Equal(6188, drive.PowerOnHours);
        Assert.Equal(1.82, drive.ActivityPercent);
    }

    [Fact]
    public void SelectDrives_WithoutLife_FallsBackToPercentageUsed()
    {
        var sensors = new[]
        {
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Temperature", "Composite Temperature", 54, 0),
            Sensor("Samsung SSD 970 EVO Plus 2TB", "Level", "Percentage Used", 4, 27),
        };

        var drive = Assert.Single(DriveSensorSelector.SelectDrives(sensors));

        Assert.Equal(96, drive.LifePercent);
        Assert.Null(drive.UsedSpacePercent);
        Assert.Null(drive.PowerOnHours);
        Assert.Null(drive.ActivityPercent);
    }

    [Fact]
    public void SelectDrives_ClampsOutOfRangeMetrics()
    {
        var sensors = new[]
        {
            Sensor("NVMe Disk", "Temperature", "Composite Temperature", 50, 0),
            Sensor("NVMe Disk", "Load", "Used Space", 120.5, 30),
            Sensor("NVMe Disk", "Level", "Life", -5, 20),
            Sensor("NVMe Disk", "Factor", "Power On Hours", -10, 24),
            Sensor("NVMe Disk", "Load", "Total Activity", 150.55, 53),
        };

        var drive = Assert.Single(DriveSensorSelector.SelectDrives(sensors));

        Assert.Equal(100, drive.UsedSpacePercent);
        Assert.Equal(0, drive.LifePercent);
        Assert.Equal(0, drive.PowerOnHours);
        Assert.Equal(100, drive.ActivityPercent);
    }

    [Fact]
    public void SelectDrives_IgnoresNonFiniteMetrics()
    {
        var sensors = new[]
        {
            Sensor("NVMe Disk", "Temperature", "Composite Temperature", 50, 0),
            Sensor("NVMe Disk", "Load", "Used Space", double.NaN, 30),
            Sensor("NVMe Disk", "Level", "Life", double.PositiveInfinity, 20),
            Sensor("NVMe Disk", "Factor", "Power On Hours", double.NaN, 24),
            Sensor("NVMe Disk", "Load", "Total Activity", double.NaN, 53),
        };

        var drive = Assert.Single(DriveSensorSelector.SelectDrives(sensors));

        Assert.Null(drive.UsedSpacePercent);
        Assert.Null(drive.LifePercent);
        Assert.Null(drive.PowerOnHours);
        Assert.Null(drive.ActivityPercent);
    }

    [Fact]
    public void SelectDrives_IgnoresOtherHardwareAndNonFiniteValues()
    {
        var sensors = new[]
        {
            Sensor("AMD Ryzen 7 5700G", "Temperature", "Core (Tctl/Tdie)", 55, 0, hardwareType: "Cpu"),
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Composite Temperature", double.NaN),
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Temperature #1", 47.5, 1),
            new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Temperature",
                Name = "Temperature #2",
                Value = null,
            },
            Sensor("Samsung SSD 980 PRO 1TB", "Temperature", "Warning Temperature", 81, 10),
        };

        var drives = DriveSensorSelector.SelectDrives(sensors);

        Assert.Single(drives);
        Assert.Equal(47.5, drives[0].TemperatureC);
    }

    [Fact]
    public void SelectDrives_EmptyInput_ReturnsEmpty()
    {
        Assert.Empty(DriveSensorSelector.SelectDrives(null));
        Assert.Empty(DriveSensorSelector.SelectDrives(Array.Empty<SensorReading>()));
    }
}
