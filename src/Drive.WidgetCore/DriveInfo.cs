namespace DriveTemperature.Widget;

public sealed record DriveInfo
{
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required double TemperatureC { get; init; }
    public double? WarningThresholdC { get; init; }
    public double? CriticalThresholdC { get; init; }
    public double? UsedSpacePercent { get; init; }
    public double? LifePercent { get; init; }
    public double? PowerOnHours { get; init; }
    public double? ActivityPercent { get; init; }
}
