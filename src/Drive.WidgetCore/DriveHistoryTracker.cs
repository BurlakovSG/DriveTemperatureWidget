using HardwareMonitorService.Core;

namespace DriveTemperature.Widget;

public sealed class DriveHistoryTracker
{
    public const int MaxHistoryPoints = 60;

    private readonly object _gate = new();
    private readonly Dictionary<string, List<double>> _histories = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _maxTemperatures = new(StringComparer.OrdinalIgnoreCase);

    public DriveTelemetryState Update(TelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            var drives = snapshot.Status == TelemetryStatus.Ok
                ? DriveSensorSelector.SelectDrives(snapshot.Sensors)
                : Array.Empty<DriveInfo>();

            if (snapshot.Status == TelemetryStatus.Ok)
            {
                foreach (var drive in drives)
                {
                    if (!_histories.TryGetValue(drive.Name, out var history))
                    {
                        history = new List<double>(MaxHistoryPoints);
                        _histories[drive.Name] = history;
                    }

                    if (history.Count >= MaxHistoryPoints)
                    {
                        history.RemoveAt(0);
                    }

                    history.Add(Math.Round(drive.TemperatureC, 1, MidpointRounding.AwayFromZero));
                    _maxTemperatures[drive.Name] = _maxTemperatures.TryGetValue(drive.Name, out var max)
                        ? Math.Max(max, drive.TemperatureC)
                        : drive.TemperatureC;
                }
            }

            var histories = new Dictionary<string, IReadOnlyList<double>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _histories)
            {
                histories[pair.Key] = pair.Value.ToArray();
            }

            var maxes = new Dictionary<string, double>(_maxTemperatures, StringComparer.OrdinalIgnoreCase);

            return new DriveTelemetryState
            {
                Snapshot = snapshot,
                Drives = drives,
                Histories = histories,
                MaxTemperatures = maxes,
            };
        }
    }
}
