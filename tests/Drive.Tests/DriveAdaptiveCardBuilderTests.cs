using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.Json;
using DriveTemperature.Widget;
using HardwareMonitorService.Core;

namespace DriveTemperature.Tests;

public sealed class DriveAdaptiveCardBuilderTests
{
    private static DriveTelemetryState BuildState(
        double first = 48.0,
        double second = 64.0,
        bool includeSecond = true,
        DateTimeOffset? timestamp = null)
    {
        var sensors = new List<SensorReading>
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
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Temperature",
                Name = "Warning Temperature",
                Value = 81,
            },
            new()
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Temperature",
                Name = "Critical Temperature",
                Value = 84,
            },
            new()
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Load",
                Name = "Used Space",
                Value = 25.16,
                Index = 30,
            },
            new()
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Level",
                Name = "Life",
                Value = 96,
                Index = 20,
            },
            new()
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Factor",
                Name = "Power On Hours",
                Value = 6188,
                Index = 24,
            },
            new()
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 980 PRO 1TB",
                SensorType = "Load",
                Name = "Total Activity",
                Value = 1.82,
                Index = 53,
            },
        };

        if (includeSecond)
        {
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Temperature",
                Name = "Composite Temperature",
                Value = second,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Temperature",
                Name = "Warning Temperature",
                Value = 81,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Temperature",
                Name = "Critical Temperature",
                Value = 84,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Load",
                Name = "Used Space",
                Value = 38.49,
                Index = 30,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Level",
                Name = "Life",
                Value = 100,
                Index = 20,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Factor",
                Name = "Power On Hours",
                Value = 4294,
                Index = 24,
            });
            sensors.Add(new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "Samsung SSD 970 EVO Plus 2TB",
                SensorType = "Load",
                Name = "Total Activity",
                Value = 0.36,
                Index = 53,
            });
        }

        var snapshot = TelemetrySnapshot.FromReading(
            TelemetryReading.Ok(60.0, 10.0, "AMD Ryzen 7 5700G", "Core (Tctl/Tdie)", sensors),
            maxTemperatureC: 60.0,
            isDemo: false) with
        {
            Timestamp = timestamp ?? new DateTimeOffset(2026, 12, 22, 15, 0, 0, TimeSpan.Zero),
        };

        var tracker = new DriveHistoryTracker();
        tracker.Update(snapshot);
        return tracker.Update(snapshot);
    }

    [Fact]
    public void Build_AutoMode_ShowsHottestDrive()
    {
        var state = BuildState();
        var payload = AdaptiveCardBuilder.Build(state);
        using var template = JsonDocument.Parse(payload.Template);
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("AdaptiveCard", template.RootElement.GetProperty("type").GetString());
        Assert.Contains("$host.widgetSize", payload.Template);
        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", data.RootElement.GetProperty("driveName").GetString());
        Assert.Equal("970 EVO Plus 2TB", data.RootElement.GetProperty("driveShortName").GetString());
        Assert.Equal("64 °C", data.RootElement.GetProperty("temperatureValue").GetString());
        Assert.Equal("64°", data.RootElement.GetProperty("temperatureShort").GetString());
        Assert.Equal("#E0A100", data.RootElement.GetProperty("temperatureColorHex").GetString());
        Assert.Equal("Занято: 38%", data.RootElement.GetProperty("usedSpaceLine").GetString());
        Assert.Equal("100 %", data.RootElement.GetProperty("lifeValue").GetString());
        Assert.Equal("4294 ч", data.RootElement.GetProperty("powerOnHoursValue").GetString());
        Assert.Equal("0.4 %", data.RootElement.GetProperty("activityValue").GetString());
        Assert.Equal("Макс: 64 °C", data.RootElement.GetProperty("maxLine").GetString());
        Assert.Equal("980 PRO 1TB · 48 °C", data.RootElement.GetProperty("otherDriveLine").GetString());
        Assert.Equal("Ещё: 980 PRO 1TB — 48 °C", data.RootElement.GetProperty("drivesLine").GetString());
        Assert.Equal(
            state.Snapshot.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            data.RootElement.GetProperty("updatedTime").GetString());
    }

    [Fact]
    public void Build_SelectedDrive_ShowsThatDrive()
    {
        var state = BuildState();

        var payload = AdaptiveCardBuilder.Build(state, "Samsung SSD 980 PRO 1TB");
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Samsung SSD 980 PRO 1TB", data.RootElement.GetProperty("driveName").GetString());
        Assert.Equal("48 °C", data.RootElement.GetProperty("temperatureValue").GetString());
        Assert.Equal("#2DA44E", data.RootElement.GetProperty("temperatureColorHex").GetString());
        Assert.Equal("Занято: 25%", data.RootElement.GetProperty("usedSpaceLine").GetString());
        Assert.Equal("96 %", data.RootElement.GetProperty("lifeValue").GetString());
        Assert.Equal("6188 ч", data.RootElement.GetProperty("powerOnHoursValue").GetString());
        Assert.Equal("1.8 %", data.RootElement.GetProperty("activityValue").GetString());
        Assert.Equal("970 EVO Plus 2TB · 64 °C", data.RootElement.GetProperty("otherDriveLine").GetString());
        Assert.Equal("Ещё: 970 EVO Plus 2TB — 64 °C", data.RootElement.GetProperty("drivesLine").GetString());
    }

    [Fact]
    public void Build_UnknownSelectedDrive_FallsBackToHottest()
    {
        var state = BuildState();

        var payload = AdaptiveCardBuilder.Build(state, "Отсутствующий диск");
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", data.RootElement.GetProperty("driveName").GetString());
    }

    [Fact]
    public void Build_SingleDrive_UsesThresholdAsSecondaryLine()
    {
        var state = BuildState(includeSecond: false);

        var payload = AdaptiveCardBuilder.Build(state, "Samsung SSD 980 PRO 1TB");
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("48 °C", data.RootElement.GetProperty("temperatureValue").GetString());
        Assert.Equal("Порог: 81 °C", data.RootElement.GetProperty("otherDriveLine").GetString());
        Assert.Equal("Датчик: Composite Temperature", data.RootElement.GetProperty("drivesLine").GetString());
    }

    [Fact]
    public void Build_OkSnapshot_IncludesAllCardImages()
    {
        var payload = AdaptiveCardBuilder.Build(BuildState());
        using var data = JsonDocument.Parse(payload.Data);
        var root = data.RootElement;

        AssertPngImage(root.GetProperty("temperatureValueImageUrl").GetString()!, "#E0A100", 100, 34);
        AssertPngImage(root.GetProperty("temperatureShortImageUrl").GetString()!, "#E0A100", 80, 34);
        AssertPngImage(
            root.GetProperty("chartImageUrl").GetString()!,
            "#E0A100",
            DriveChartImage.MediumWidth * DriveChartImage.RenderScale,
            DriveChartImage.MediumHeight * DriveChartImage.RenderScale);
        AssertPngImage(
            root.GetProperty("smallChartImageUrl").GetString()!,
            "#E0A100",
            DriveChartImage.SmallWidth * DriveChartImage.RenderScale,
            DriveChartImage.SmallHeight * DriveChartImage.RenderScale);
        AssertPngImage(
            root.GetProperty("largeChartImageUrl").GetString()!,
            "#E0A100",
            DriveChartImage.LargeWidth * DriveChartImage.RenderScale,
            DriveChartImage.LargeHeight * DriveChartImage.RenderScale);
        AssertPngImage(root.GetProperty("scaleLegendImageUrl").GetString()!, "#E0A100", DriveScaleLegendImage.Width, DriveScaleLegendImage.Height);
    }

    [Fact]
    public void Build_NoDrivesYet_ShowsWaitingStatusCard()
    {
        var state = new DriveHistoryTracker().Update(TelemetrySnapshot.FromReading(
            TelemetryReading.Ok(60.0, 10.0, "CPU", "Core", Array.Empty<SensorReading>()),
            maxTemperatureC: 60.0,
            isDemo: false));

        var payload = AdaptiveCardBuilder.Build(state);
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Ожидание данных о накопителях", data.RootElement.GetProperty("title").GetString());
        Assert.DoesNotContain("$host.widgetSize", payload.Template);
    }

    [Fact]
    public void Build_NullState_ShowsServiceUnavailableStatusCard()
    {
        var payload = AdaptiveCardBuilder.Build(null);
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Нет связи со службой", data.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public void Build_StartingSnapshot_ShowsConnectingStatus()
    {
        var payload = AdaptiveCardBuilder.Build(DriveTelemetryState.Starting());
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Подключение к службе…", data.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public void BuildCustomization_ProvidesDriveChoiceSetAndSaveAction()
    {
        var state = BuildState();

        var payload = AdaptiveCardBuilder.BuildCustomization(state, "Samsung SSD 980 PRO 1TB");
        using var card = JsonDocument.Parse(payload.Template);

        Assert.Equal("{}", payload.Data);

        var choiceSet = card.RootElement.GetProperty("body").EnumerateArray()
            .Single(block => block.GetProperty("type").GetString() == "Input.ChoiceSet");
        Assert.Equal("drive", choiceSet.GetProperty("id").GetString());
        Assert.Equal("Samsung SSD 980 PRO 1TB", choiceSet.GetProperty("value").GetString());

        var choices = choiceSet.GetProperty("choices").EnumerateArray().ToList();
        Assert.Equal(3, choices.Count);
        Assert.Equal("auto", choices[0].GetProperty("value").GetString());
        Assert.Equal("Авто (самый горячий)", choices[0].GetProperty("title").GetString());
        Assert.Equal("Samsung SSD 970 EVO Plus 2TB", choices[1].GetProperty("value").GetString());
        Assert.Contains("64 °C", choices[1].GetProperty("title").GetString());
        Assert.Equal("Samsung SSD 980 PRO 1TB", choices[2].GetProperty("value").GetString());
        Assert.Contains("48 °C", choices[2].GetProperty("title").GetString());

        var actions = card.RootElement.GetProperty("actions").EnumerateArray().ToList();
        Assert.Contains(actions, a =>
            a.GetProperty("verb").GetString() == "saveDrive" &&
            a.GetProperty("title").GetString() == "Сохранить");
        Assert.Contains(actions, a => a.GetProperty("verb").GetString() == "exitCustomization");
    }

    [Fact]
    public void BuildCustomization_AutoSelection_SelectsAutoChoice()
    {
        var state = BuildState();

        var payload = AdaptiveCardBuilder.BuildCustomization(state, null);
        using var card = JsonDocument.Parse(payload.Template);

        var choiceSet = card.RootElement.GetProperty("body").EnumerateArray()
            .Single(block => block.GetProperty("type").GetString() == "Input.ChoiceSet");
        Assert.Equal("auto", choiceSet.GetProperty("value").GetString());
    }

    [Fact]
    public void BuildCustomization_UnknownSelection_FallsBackToAutoChoice()
    {
        var state = BuildState();

        var payload = AdaptiveCardBuilder.BuildCustomization(state, "Отсутствующий диск");
        using var card = JsonDocument.Parse(payload.Template);

        var choiceSet = card.RootElement.GetProperty("body").EnumerateArray()
            .Single(block => block.GetProperty("type").GetString() == "Input.ChoiceSet");
        Assert.Equal("auto", choiceSet.GetProperty("value").GetString());
    }

    [Fact]
    public void BuildCustomization_WithoutDrives_ShowsHintAndOnlyExitAction()
    {
        var payload = AdaptiveCardBuilder.BuildCustomization(null, null);
        using var card = JsonDocument.Parse(payload.Template);

        Assert.DoesNotContain(
            card.RootElement.GetProperty("body").EnumerateArray(),
            block => block.GetProperty("type").GetString() == "Input.ChoiceSet");
        var text = string.Join(
            " ",
            card.RootElement.GetProperty("body").EnumerateArray()
                .Where(block => block.GetProperty("type").GetString() == "TextBlock")
                .Select(block => block.GetProperty("text").GetString()));
        Assert.Contains("Накопители пока не найдены", text);

        var actions = card.RootElement.GetProperty("actions").EnumerateArray().ToList();
        Assert.Single(actions);
        Assert.Equal("exitCustomization", actions[0].GetProperty("verb").GetString());
    }

    [Fact]
    public void Build_WithoutDiskMetrics_ShowsDashes()
    {
        var sensors = new[]
        {
            new SensorReading
            {
                HardwareType = "Storage",
                HardwareName = "NVMe Disk",
                SensorType = "Temperature",
                Name = "Composite Temperature",
                Value = 50,
            },
        };
        var snapshot = TelemetrySnapshot.FromReading(
            TelemetryReading.Ok(60.0, 10.0, "CPU", "Core", sensors),
            maxTemperatureC: 60.0,
            isDemo: false);
        var state = new DriveHistoryTracker().Update(snapshot);

        var payload = AdaptiveCardBuilder.Build(state, "NVMe Disk");
        using var data = JsonDocument.Parse(payload.Data);

        Assert.Equal("Занято: —", data.RootElement.GetProperty("usedSpaceLine").GetString());
        Assert.Equal("—", data.RootElement.GetProperty("lifeValue").GetString());
        Assert.Equal("—", data.RootElement.GetProperty("powerOnHoursValue").GetString());
        Assert.Equal("—", data.RootElement.GetProperty("activityValue").GetString());
    }

    [Fact]
    public void Template_UsesDiskMetricTilesAndShowsUsedSpaceInMediumAndLarge()
    {
        var payload = AdaptiveCardBuilder.Build(BuildState());
        using var template = JsonDocument.Parse(payload.Template);

        var texts = CollectPropertyValues(template.RootElement, "text");
        Assert.Contains("РЕСУРС", texts);
        Assert.Contains("НАРАБОТКА", texts);
        Assert.Contains("АКТИВНОСТЬ", texts);
        Assert.Contains("ОБНОВЛЕНО", texts);
        Assert.DoesNotContain("МАКСИМУМ", texts);
        Assert.DoesNotContain("ПОРОГ", texts);
        Assert.DoesNotContain("КРИТИЧНО", texts);
        Assert.Contains("${lifeValue}", texts);
        Assert.Contains("${powerOnHoursValue}", texts);
        Assert.Contains("${activityValue}", texts);
        Assert.DoesNotContain("${maxValue}", texts);
        Assert.DoesNotContain("${warningValue}", texts);
        Assert.DoesNotContain("${criticalValue}", texts);
        Assert.DoesNotContain("${usedSpaceText}", texts);
        Assert.Equal(2, texts.Count(text => text == "${usedSpaceLine}"));
    }

    private static List<string> CollectPropertyValues(JsonElement element, string propertyName)
    {
        var values = new List<string>();

        void Walk(JsonElement node)
        {
            switch (node.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in node.EnumerateObject())
                    {
                        if (property.Name == propertyName && property.Value.ValueKind == JsonValueKind.String)
                        {
                            values.Add(property.Value.GetString()!);
                        }

                        Walk(property.Value);
                    }
                    break;

                case JsonValueKind.Array:
                    foreach (var item in node.EnumerateArray())
                    {
                        Walk(item);
                    }
                    break;
            }
        }

        Walk(element);
        return values;
    }

    private static void AssertPngImage(string dataUri, string hexColor, int width, int height)
    {
        using var bitmap = DecodePng(dataUri);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        var target = ColorTranslator.FromHtml(hexColor);
        var found = false;
        for (var y = 0; y < bitmap.Height && !found; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 200 &&
                    Math.Abs(pixel.R - target.R) <= 8 &&
                    Math.Abs(pixel.G - target.G) <= 8 &&
                    Math.Abs(pixel.B - target.B) <= 8)
                {
                    found = true;
                    break;
                }
            }
        }

        Assert.True(found, $"Image does not contain color {hexColor}.");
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
}
