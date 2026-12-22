using HardwareMonitorService.Core;

namespace DriveTemperature.Widget;

public static class DriveSensorSelector
{
    private const string CompositeSensorName = "Composite Temperature";

    public static IReadOnlyList<DriveInfo> SelectDrives(IEnumerable<SensorReading?>? sensors)
    {
        if (sensors is null)
        {
            return Array.Empty<DriveInfo>();
        }

        var byHardware = new Dictionary<string, List<SensorReading>>(StringComparer.OrdinalIgnoreCase);
        foreach (var sensor in sensors)
        {
            if (sensor is null ||
                sensor.Value is not double value ||
                !double.IsFinite(value) ||
                !IsStorageSensor(sensor))
            {
                continue;
            }

            if (!byHardware.TryGetValue(sensor.HardwareName, out var list))
            {
                list = new List<SensorReading>();
                byHardware[sensor.HardwareName] = list;
            }

            list.Add(sensor);
        }

        var drives = new List<DriveInfo>();
        foreach (var pair in byHardware)
        {
            var temperatures = pair.Value
                .Where(sensor => string.Equals(sensor.SensorType, "Temperature", StringComparison.OrdinalIgnoreCase))
                .Where(sensor => sensor.Value is double value && double.IsFinite(value))
                .ToList();
            if (temperatures.Count == 0)
            {
                continue;
            }

            var primary = SelectPrimaryTemperature(temperatures);
            if (primary?.Value is not double primaryValue || !double.IsFinite(primaryValue))
            {
                continue;
            }

            var warning = FindThreshold(temperatures, "Warning");
            var critical = FindThreshold(temperatures, "Critical");
            var life = FindValue(pair.Value, "Level", "Life");
            var percentageUsed = FindValue(pair.Value, "Level", "Percentage Used");

            drives.Add(new DriveInfo
            {
                Name = pair.Key,
                ShortName = DriveNameFormatter.Shorten(pair.Key),
                TemperatureC = Math.Round(primaryValue, 1, MidpointRounding.AwayFromZero),
                WarningThresholdC = warning,
                CriticalThresholdC = critical,
                UsedSpacePercent = ClampPercent(FindValue(pair.Value, "Load", "Used Space")),
                LifePercent = life is double lifeValue
                    ? ClampPercent(lifeValue)
                    : percentageUsed is double usedValue
                        ? ClampPercent(100d - usedValue)
                        : null,
                PowerOnHours = FindValue(pair.Value, "Factor", "Power On Hours") is double hours
                    ? Math.Max(0d, hours)
                    : null,
                ActivityPercent = ClampPercent(FindValue(pair.Value, "Load", "Total Activity")),
            });
        }

        return drives
            .OrderBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static SensorReading? SelectPrimaryTemperature(List<SensorReading> temperatures)
    {
        var composite = temperatures.FirstOrDefault(sensor =>
            string.Equals(sensor.Name, CompositeSensorName, StringComparison.OrdinalIgnoreCase));
        if (composite is not null)
        {
            return composite;
        }

        var regular = temperatures.FirstOrDefault(sensor => !IsThresholdSensor(sensor));
        return regular ?? temperatures[0];
    }

    private static double? FindThreshold(List<SensorReading> temperatures, string keyword)
    {
        var sensor = temperatures.FirstOrDefault(candidate =>
            candidate.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        return sensor?.Value is double value && double.IsFinite(value)
            ? Math.Round(value, 1, MidpointRounding.AwayFromZero)
            : null;
    }

    private static double? FindValue(List<SensorReading> sensors, string sensorType, string name)
    {
        var sensor = sensors.FirstOrDefault(candidate =>
            string.Equals(candidate.SensorType, sensorType, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        return sensor?.Value is double value && double.IsFinite(value) ? value : null;
    }

    private static double? ClampPercent(double? value) =>
        value is double v && double.IsFinite(v) ? Math.Clamp(v, 0d, 100d) : null;

    private static bool IsThresholdSensor(SensorReading sensor) =>
        sensor.Name.Contains("Warning", StringComparison.OrdinalIgnoreCase) ||
        sensor.Name.Contains("Critical", StringComparison.OrdinalIgnoreCase);

    private static bool IsStorageSensor(SensorReading sensor) =>
        string.Equals(sensor.HardwareType, "Storage", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sensor.ParentHardwareType, "Storage", StringComparison.OrdinalIgnoreCase);
}
