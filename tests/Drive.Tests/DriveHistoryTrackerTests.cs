using DriveTemperature.Widget;
using HardwareMonitorService.Core;

namespace DriveTemperature.Tests;

public sealed class DriveHistoryTrackerTests
{
    private static TelemetrySnapshot SnapshotWithTemperatures(double first, double second)
    {
        return TelemetrySnapshot.FromReading(
            TelemetryReading.Ok(60, 10, "CPU", "Core", new SensorReading[]
            {
                new()
                {
                    HardwareType = "Storage",
                    HardwareName = "Samsung SSD 980 PRO 1TB",
                    SensorType = "Temperature",
                    Name = "Composite Temperature",
                    Value = first,
                },
                new()
                {
                    HardwareType = "Storage",
                    HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                    SensorType = "Temperature",
                    Name = "Composite Temperature",
                    Value = second,
                },
            }),
            maxTemperatureC: 60,
            isDemo: false);
    }

    [Fact]
    public void Update_AccumulatesHistoryAndMaximumPerDrive()
    {
        var tracker = new DriveHistoryTracker();

        var first = tracker.Update(SnapshotWithTemperatures(48.0, 54.0));
        var second = tracker.Update(SnapshotWithTemperatures(50.4, 53.0));

        Assert.Equal(2, first.Drives.Count);
        Assert.Equal(new[] { 48.0 }, first.HistoryFor("Samsung SSD 980 PRO 1TB"));
        Assert.Equal(new[] { 48.0, 50.4 }, second.HistoryFor("Samsung SSD 980 PRO 1TB"));
        Assert.Equal(50.4, second.MaxFor("Samsung SSD 980 PRO 1TB", 50.4));
        Assert.Equal(54.0, second.MaxFor("Samsung SSD 970 EVO Plus 2TB", 53.0));
        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", second.Hottest?.Name);
    }

    [Fact]
    public void Update_TrimsHistoryToMaxPoints()
    {
        var tracker = new DriveHistoryTracker();

        for (var i = 0; i < DriveHistoryTracker.MaxHistoryPoints + 5; i++)
        {
            tracker.Update(SnapshotWithTemperatures(40.0 + i, 50.0));
        }

        var state = tracker.Update(SnapshotWithTemperatures(100.0, 50.0));
        var history = state.HistoryFor("Samsung SSD 980 PRO 1TB");

        Assert.Equal(DriveHistoryTracker.MaxHistoryPoints, history.Count);
        Assert.Equal(100.0, history[^1]);
        Assert.Equal(46.0, history[0]);
        Assert.Equal(104.0, state.MaxFor("Samsung SSD 980 PRO 1TB", 100.0));
    }

    [Fact]
    public void Update_NonOkSnapshot_ClearsDrivesButKeepsHistory()
    {
        var tracker = new DriveHistoryTracker();
        tracker.Update(SnapshotWithTemperatures(48.0, 54.0));

        var unavailable = tracker.Update(TelemetrySnapshot.Unavailable("Служба мониторинга не запущена"));

        Assert.Empty(unavailable.Drives);
        Assert.Equal(2, unavailable.Histories.Count);
        Assert.Equal(new[] { 48.0 }, unavailable.HistoryFor("Samsung SSD 980 PRO 1TB"));
    }

    [Fact]
    public void ResolveActiveDrive_SelectedDriveOverridesHottest()
    {
        var state = new DriveHistoryTracker().Update(SnapshotWithTemperatures(48.0, 54.0));

        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", state.ResolveActiveDrive(null)?.Name);
        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", state.ResolveActiveDrive("unknown")?.Name);
        Assert.Equal("Samsung SSD 980 PRO 1TB", state.ResolveActiveDrive("Samsung SSD 980 PRO 1TB")?.Name);
        Assert.Equal("Samsung SSD 980 PRO 1TB", state.ResolveActiveDrive("samsung ssd 980 pro 1tb")?.Name);
    }
}
