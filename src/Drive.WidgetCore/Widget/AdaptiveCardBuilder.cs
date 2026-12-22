using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using HardwareMonitorService.Core;

namespace DriveTemperature.Widget;

public sealed record WidgetCardPayload(string Template, string Data);

public static class AdaptiveCardBuilder
{
    private const string CompositeSensorName = "Composite Temperature";

    private static readonly Lazy<string> MainTemplate = new(() => LoadTemplate("DriveTemperature.WidgetCore.WidgetTemplate.json"));
    private static readonly Lazy<string> StatusTemplate = new(() => LoadTemplate("DriveTemperature.WidgetCore.StatusTemplate.json"));

    public static WidgetCardPayload Build(DriveTelemetryState? state, string? selectedDriveName = null)
    {
        if (state is null)
        {
            return BuildStatus(
                "Нет связи со службой",
                "Служба мониторинга не запущена или недоступна. Установите или запустите службу HardwareMonitorService.");
        }

        var snapshot = state.Snapshot;
        if (snapshot.Status != TelemetryStatus.Ok)
        {
            return BuildStatusForSnapshot(snapshot);
        }

        var active = state.ResolveActiveDrive(selectedDriveName);
        if (active is null || !double.IsFinite(active.TemperatureC))
        {
            return BuildStatus(
                "Ожидание данных о накопителях",
                "Служба мониторинга ещё не передала датчики температуры накопителей.");
        }

        return BuildDataCard(state, active);
    }

    public static WidgetCardPayload BuildCustomization(DriveTelemetryState? state, string? selectedDriveName)
    {
        var drives = state?.Drives ?? Array.Empty<DriveInfo>();
        var selectedName = drives
            .FirstOrDefault(drive => string.Equals(drive.Name, selectedDriveName?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?.Name;

        var body = new JsonArray
        {
            CreateTextBlock("НАСТРОЙКА ВИДЖЕТА", size: "small", bold: true, subtle: true, spacing: "none"),
            CreateTextBlock("Температура диска", size: "medium", bold: true, spacing: "small", wrap: true),
            CreateTextBlock(
                "Выберите накопитель, температуру которого показывать на виджете.",
                subtle: true,
                spacing: "small",
                wrap: true),
        };

        if (drives.Count == 0)
        {
            body.Add(CreateTextBlock(
                "Накопители пока не найдены. Данные появятся, когда служба мониторинга передаст датчики дисков.",
                size: "small",
                subtle: true,
                spacing: "small",
                wrap: true));
        }
        else
        {
            var choices = new JsonArray
            {
                new JsonObject
                {
                    ["title"] = "Авто (самый горячий)",
                    ["value"] = "auto",
                },
            };

            foreach (var drive in drives.OrderBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase))
            {
                choices.Add(new JsonObject
                {
                    ["title"] = drive.Name + " — " + FormatTemperature(drive.TemperatureC),
                    ["value"] = drive.Name,
                });
            }

            body.Add(new JsonObject
            {
                ["type"] = "Input.ChoiceSet",
                ["id"] = "drive",
                ["value"] = selectedName ?? "auto",
                ["choices"] = choices,
                ["style"] = "compact",
                ["placeholder"] = "Выберите диск",
                ["isRequired"] = true,
                ["errorMessage"] = "Выберите диск из списка.",
            });
        }

        var actions = new JsonArray();
        if (drives.Count > 0)
        {
            actions.Add(new JsonObject
            {
                ["type"] = "Action.Execute",
                ["title"] = "Сохранить",
                ["verb"] = "saveDrive",
                ["style"] = "positive",
            });
        }

        actions.Add(new JsonObject
        {
            ["type"] = "Action.Execute",
            ["title"] = "Отмена",
            ["verb"] = "exitCustomization",
        });

        var card = new JsonObject
        {
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["type"] = "AdaptiveCard",
            ["version"] = "1.5",
            ["body"] = body,
            ["actions"] = actions,
        };

        return new WidgetCardPayload(card.ToJsonString(TelemetryProtocol.JsonOptions), "{}");
    }

    private static JsonObject CreateTextBlock(
        string text,
        string size = "default",
        bool bold = false,
        bool subtle = false,
        string spacing = "default",
        bool wrap = false)
    {
        var block = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = text,
            ["size"] = size,
            ["spacing"] = spacing,
            ["wrap"] = wrap,
        };

        if (bold)
        {
            block["weight"] = "bolder";
        }

        if (subtle)
        {
            block["isSubtle"] = true;
        }

        return block;
    }

    private static WidgetCardPayload BuildStatusForSnapshot(TelemetrySnapshot snapshot)
    {
        switch (snapshot.Status)
        {
            case TelemetryStatus.Starting:
                return BuildStatus("Подключение к службе…", "Ожидание данных от службы мониторинга накопителей.");

            case TelemetryStatus.AccessDenied:
                return BuildStatus(
                    "Нужны права администратора",
                    snapshot.Message ?? "Службе мониторинга не хватает прав для чтения датчиков накопителей.");

            default:
                var message = snapshot.Message ?? "Датчики накопителей недоступны";
                if (message == "Нужен драйвер PawnIO")
                {
                    return BuildStatus(
                        "Нужен драйвер PawnIO",
                        "Установите PawnIO с pawnio.eu и перезапустите службу HardwareMonitorService.");
                }

                if (message.Contains("Служба мониторинга", StringComparison.OrdinalIgnoreCase))
                {
                    return BuildStatus(message, "Убедитесь, что служба HardwareMonitorService установлена и запущена.");
                }

                return BuildStatus(
                    message,
                    "Служба мониторинга не смогла прочитать датчики накопителей. Подробности — в журнале службы.");
        }
    }

    private static WidgetCardPayload BuildStatus(string title, string message)
    {
        var data = new Dictionary<string, string>
        {
            ["title"] = title,
            ["message"] = message,
        };

        return new WidgetCardPayload(StatusTemplate.Value, JsonSerializer.Serialize(data, TelemetryProtocol.JsonOptions));
    }

    private static WidgetCardPayload BuildDataCard(DriveTelemetryState state, DriveInfo active)
    {
        var snapshot = state.Snapshot;
        var roundedTemperature = Math.Round(active.TemperatureC, MidpointRounding.AwayFromZero);
        var temperatureText = roundedTemperature.ToString("0", CultureInfo.InvariantCulture);
        var descriptor = DriveTemperatureScale.Describe(roundedTemperature);

        var updatedTime = snapshot.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        var history = state.HistoryFor(active.Name);
        var maxValue = FormatTemperature(state.MaxFor(active.Name, active.TemperatureC));
        var usedSpaceLine = "Занято: " + FormatPercent(active.UsedSpacePercent, withSpace: false);
        var lifeValue = FormatPercent(active.LifePercent, withSpace: true);
        var powerOnHoursValue = FormatHours(active.PowerOnHours);
        var activityValue = FormatActivity(active.ActivityPercent);

        var others = state.Drives
            .Where(drive => !string.Equals(drive.Name, active.Name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(drive => drive.TemperatureC)
            .ThenBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var otherDriveLine = others.Count switch
        {
            0 => active.WarningThresholdC is double warningThreshold
                ? "Порог: " + FormatTemperature(warningThreshold)
                : "Один накопитель",
            1 => $"{others[0].ShortName} · {FormatTemperature(others[0].TemperatureC)}",
            _ => $"Ещё {others.Count}: до {FormatTemperature(others[0].TemperatureC)}",
        };

        var drivesLine = others.Count == 0
            ? "Датчик: " + CompositeSensorName
            : "Ещё: " + string.Join(" · ", others.Select(drive => $"{drive.ShortName} — {FormatTemperature(drive.TemperatureC)}"));

        var data = new Dictionary<string, string>
        {
            ["driveName"] = active.Name,
            ["driveShortName"] = active.ShortName,
            ["temperatureValue"] = temperatureText + " °C",
            ["temperatureShort"] = temperatureText + "°",
            ["temperatureColorHex"] = descriptor.HexColor,
            ["temperatureValueImageUrl"] = WidgetTextImage.TemperatureValue(temperatureText + " °C", descriptor.HexColor),
            ["temperatureShortImageUrl"] = WidgetTextImage.TemperatureShort(temperatureText + "°", descriptor.HexColor),
            ["maxLine"] = "Макс: " + maxValue,
            ["usedSpaceLine"] = usedSpaceLine,
            ["lifeValue"] = lifeValue,
            ["powerOnHoursValue"] = powerOnHoursValue,
            ["activityValue"] = activityValue,
            ["otherDriveLine"] = otherDriveLine,
            ["drivesLine"] = drivesLine,
            ["updatedTime"] = updatedTime,
            ["updatedIconTime"] = "⟳ " + updatedTime,
            ["spacerImageUrl"] = WidgetIcons.TransparentPixelDataUri,
            ["chartImageUrl"] = DriveChartImage.BuildMediumDataUri(history, roundedTemperature),
            ["smallChartImageUrl"] = DriveChartImage.BuildSmallDataUri(history, roundedTemperature),
            ["largeChartImageUrl"] = DriveChartImage.BuildLargeDataUri(history, roundedTemperature),
            ["scaleLegendImageUrl"] = DriveScaleLegendImage.BuildDataUri(descriptor.Band),
        };

        return new WidgetCardPayload(MainTemplate.Value, JsonSerializer.Serialize(data, TelemetryProtocol.JsonOptions));
    }

    private static string FormatTemperature(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " °C";

    private static string FormatPercent(double? value, bool withSpace) =>
        value is double percent && double.IsFinite(percent)
            ? Math.Round(Math.Clamp(percent, 0d, 100d), MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) +
              (withSpace ? " %" : "%")
            : "—";

    private static string FormatActivity(double? value) =>
        value is double activity && double.IsFinite(activity)
            ? Math.Round(Math.Clamp(activity, 0d, 100d), 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture) + " %"
            : "—";

    private static string FormatHours(double? value) =>
        value is double hours && double.IsFinite(hours)
            ? Math.Round(Math.Max(0d, hours), MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " ч"
            : "—";

    private static string LoadTemplate(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден встроенный ресурс шаблона: {resourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
