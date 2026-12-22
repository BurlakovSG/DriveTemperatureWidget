namespace DriveTemperature.Widget;

public enum DriveTemperatureBand
{
    Cool,
    Warm,
    Hot,
    Critical,
}

public sealed record DriveTemperatureDescriptor(
    DriveTemperatureBand Band,
    string HexColor,
    string StatusLabel,
    string StatusHint);

public static class DriveTemperatureScale
{
    public const double WarmThresholdC = 60d;
    public const double HotThresholdC = 70d;
    public const double CriticalThresholdC = 80d;

    public const string CoolHexColor = "#2DA44E";
    public const string WarmHexColor = "#E0A100";
    public const string HotHexColor = "#E67E22";
    public const string CriticalHexColor = "#D93025";

    public static DriveTemperatureBand GetBand(double temperatureC)
    {
        if (temperatureC >= CriticalThresholdC)
        {
            return DriveTemperatureBand.Critical;
        }

        if (temperatureC >= HotThresholdC)
        {
            return DriveTemperatureBand.Hot;
        }

        if (temperatureC >= WarmThresholdC)
        {
            return DriveTemperatureBand.Warm;
        }

        return DriveTemperatureBand.Cool;
    }

    public static DriveTemperatureDescriptor Describe(double temperatureC) => GetBand(temperatureC) switch
    {
        DriveTemperatureBand.Critical => new DriveTemperatureDescriptor(
            DriveTemperatureBand.Critical, CriticalHexColor, "КРИТИЧНО", "Критический нагрев накопителя"),
        DriveTemperatureBand.Hot => new DriveTemperatureDescriptor(
            DriveTemperatureBand.Hot, HotHexColor, "ГОРЯЧО", "Высокая температура накопителя"),
        DriveTemperatureBand.Warm => new DriveTemperatureDescriptor(
            DriveTemperatureBand.Warm, WarmHexColor, "ТЕПЛО", "Повышенная температура накопителя"),
        _ => new DriveTemperatureDescriptor(
            DriveTemperatureBand.Cool, CoolHexColor, "НОРМА", "Температура накопителя в норме"),
    };
}
