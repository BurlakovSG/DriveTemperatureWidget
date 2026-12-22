using HardwareMonitorService.Core;

namespace DriveTemperature.Widget;

public sealed record DriveTelemetryState
{
    public required TelemetrySnapshot Snapshot { get; init; }
    public IReadOnlyList<DriveInfo> Drives { get; init; } = Array.Empty<DriveInfo>();
    public IReadOnlyDictionary<string, IReadOnlyList<double>> Histories { get; init; } =
        new Dictionary<string, IReadOnlyList<double>>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> MaxTemperatures { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

    public static DriveTelemetryState Starting() => new()
    {
        Snapshot = TelemetrySnapshot.Starting(),
    };

    public DriveInfo? Hottest => Drives
        .OrderByDescending(drive => drive.TemperatureC)
        .ThenBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();

    public DriveInfo? ResolveActiveDrive(string? selectedDriveName)
    {
        if (!string.IsNullOrWhiteSpace(selectedDriveName))
        {
            var selected = Drives.FirstOrDefault(drive =>
                string.Equals(drive.Name, selectedDriveName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (selected is not null)
            {
                return selected;
            }
        }

        return Hottest;
    }

    public IReadOnlyList<double> HistoryFor(string driveName) =>
        Histories.TryGetValue(driveName, out var history) ? history : Array.Empty<double>();

    public double MaxFor(string driveName, double currentTemperature) =>
        MaxTemperatures.TryGetValue(driveName, out var max) ? max : currentTemperature;
}
