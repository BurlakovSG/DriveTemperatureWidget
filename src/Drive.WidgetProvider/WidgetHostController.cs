using System.Text.Json;
using DriveTemperature.Widget;
using HardwareMonitorService.Core;
using Microsoft.Windows.Widgets;
using Microsoft.Windows.Widgets.Providers;

namespace DriveTemperature.WidgetProvider;

public sealed class WidgetHostController : IDisposable
{
    public const string DefinitionId = "DriveTemperature_Widget";

    internal static readonly TelemetrySubscription DriveSubscription = new()
    {
        HardwareTypes = new[] { "Storage" },
        SensorTypes = new[] { "Temperature", "Level", "Load", "Factor" },
    };

    private static readonly TimeSpan EmptyShutdownDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StartupIdleTimeout = TimeSpan.FromMinutes(2);
    private static readonly Lazy<WidgetHostController> LazyInstance = new(
        () => new WidgetHostController(),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly object _stateGate = new();
    private readonly object _updateGate = new();
    private readonly Dictionary<string, WidgetState> _widgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _sentTemplates = new(StringComparer.Ordinal);
    private readonly DriveHistoryTracker _historyTracker = new();
    private readonly TelemetryPipeClient _telemetryClient;
    private readonly Timer _idleTimer;

    private DriveTelemetryState _latestState = DriveTelemetryState.Starting();
    private TelemetryStatus? _lastLoggedStatus;
    private string? _lastDriveSignature;
    private bool _telemetryDesired;
    private bool _disposed;

    public static WidgetHostController Instance => LazyInstance.Value;

    private WidgetHostController()
    {
        _telemetryClient = new TelemetryPipeClient(subscription: DriveSubscription);
        _telemetryClient.SnapshotReceived += OnSnapshotReceived;
        _telemetryClient.ConnectionChanged += OnConnectionChanged;
        _idleTimer = new Timer(_ => OnIdleTimer(), null, StartupIdleTimeout, Timeout.InfiniteTimeSpan);

        RecoverWidgets();
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        var widgetId = widgetContext.Id;
        var definitionId = widgetContext.DefinitionId;
        ProviderLog.Info($"CreateWidget id={widgetId} definition={definitionId} size={widgetContext.Size}");

        if (!string.Equals(definitionId, DefinitionId, StringComparison.Ordinal))
        {
            ProviderLog.Info($"Rejecting unknown widget definition '{definitionId}'");
            TryDeleteWidget(widgetId);
            return;
        }

        lock (_stateGate)
        {
            _widgets[widgetId] = new WidgetState
            {
                Id = widgetId,
                DefinitionId = definitionId,
                IsActive = true,
                Size = widgetContext.Size,
            };
            _sentTemplates.Remove(widgetId);
        }

        CancelIdleShutdown();
        EnsureTelemetryStarted();
        SendUpdate(widgetId);
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        ProviderLog.Info($"DeleteWidget id={widgetId}");
        bool empty;

        lock (_stateGate)
        {
            _widgets.Remove(widgetId);
            _sentTemplates.Remove(widgetId);
            empty = _widgets.Count == 0;
        }

        if (empty)
        {
            StopTelemetry();
            _idleTimer.Change(EmptyShutdownDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Activate(WidgetContext widgetContext)
    {
        var widgetId = widgetContext.Id;
        var definitionId = widgetContext.DefinitionId;
        ProviderLog.Info($"Activate id={widgetId} size={widgetContext.Size}");

        if (!string.Equals(definitionId, DefinitionId, StringComparison.Ordinal))
        {
            return;
        }

        lock (_stateGate)
        {
            if (!_widgets.TryGetValue(widgetId, out var state))
            {
                state = new WidgetState
                {
                    Id = widgetId,
                    DefinitionId = definitionId,
                    IsActive = true,
                    Size = widgetContext.Size,
                };
                _widgets[widgetId] = state;
            }
            else
            {
                state.IsActive = true;
                state.Size = widgetContext.Size;
            }

            _sentTemplates.Remove(widgetId);
        }

        CancelIdleShutdown();
        EnsureTelemetryStarted();
        SendUpdate(widgetId);
    }

    public void Deactivate(string widgetId)
    {
        ProviderLog.Info($"Deactivate id={widgetId}");
        bool anyActive;

        lock (_stateGate)
        {
            if (_widgets.TryGetValue(widgetId, out var state))
            {
                state.IsActive = false;
            }

            anyActive = _widgets.Values.Any(widget => widget.IsActive);
        }

        if (!anyActive)
        {
            ProviderLog.Info("No active widgets; keeping telemetry connection warm");
        }
    }

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        var widgetContext = contextChangedArgs.WidgetContext;
        var widgetId = widgetContext.Id;
        ProviderLog.Info($"OnWidgetContextChanged id={widgetId} size={widgetContext.Size}");

        lock (_stateGate)
        {
            if (_widgets.TryGetValue(widgetId, out var state))
            {
                state.Size = widgetContext.Size;
            }

            _sentTemplates.Remove(widgetId);
        }

        SendUpdate(widgetId);
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        var widgetContext = actionInvokedArgs.WidgetContext;
        var widgetId = widgetContext?.Id;
        var verb = actionInvokedArgs.Verb ?? string.Empty;
        ProviderLog.Info($"OnActionInvoked id={widgetId} verb={verb} data={actionInvokedArgs.Data}");

        if (widgetId is null)
        {
            return;
        }

        if (string.Equals(verb, "saveDrive", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseDriveSelection(actionInvokedArgs.Data, out var driveName))
            {
                ProviderLog.Info($"Action 'saveDrive' has unexpected data (data='{actionInvokedArgs.Data}')");
                return;
            }

            UpdateWidgetState(
                widgetId,
                state =>
                {
                    state.SelectedDriveName = driveName;
                    state.InCustomization = false;
                },
                $"Saved drive selection '{driveName ?? "auto"}'");
        }
        else if (string.Equals(verb, "selectDrive", StringComparison.OrdinalIgnoreCase))
        {
            var driveName = ParseDriveName(actionInvokedArgs.Data);
            if (string.IsNullOrWhiteSpace(driveName))
            {
                ProviderLog.Info($"Action 'selectDrive' has no drive name (data='{actionInvokedArgs.Data}')");
                return;
            }

            UpdateWidgetState(
                widgetId,
                state =>
                {
                    state.SelectedDriveName = driveName;
                    state.InCustomization = false;
                },
                $"Selected drive '{driveName}'");
        }
        else if (string.Equals(verb, "selectAuto", StringComparison.OrdinalIgnoreCase))
        {
            UpdateWidgetState(
                widgetId,
                state =>
                {
                    state.SelectedDriveName = null;
                    state.InCustomization = false;
                },
                "Selected automatic (hottest) drive");
        }
        else if (string.Equals(verb, "exitCustomization", StringComparison.OrdinalIgnoreCase))
        {
            UpdateWidgetState(
                widgetId,
                state => state.InCustomization = false,
                "Exited customization");
        }
        else if (string.Equals(verb, "refresh", StringComparison.OrdinalIgnoreCase))
        {
            EnsureTelemetryStarted();
            SendUpdate(widgetId);
        }
    }

    public void OnAnalyticsInfoReported(WidgetAnalyticsInfoReportedArgs analyticsInfoReportedArgs)
    {
        var widgetId = analyticsInfoReportedArgs.WidgetContext?.Id;
        var analyticsJson = analyticsInfoReportedArgs.AnalyticsJson;
        ProviderLog.Info($"OnAnalyticsInfoReported id={widgetId} json={analyticsJson}");

        if (widgetId is null || !IsExitCustomizationAnalytics(analyticsJson))
        {
            return;
        }

        bool wasInCustomization;
        lock (_stateGate)
        {
            wasInCustomization = _widgets.TryGetValue(widgetId, out var state) && state.InCustomization;
        }

        if (wasInCustomization)
        {
            UpdateWidgetState(
                widgetId,
                state => state.InCustomization = false,
                "Exited customization (analytics)");
        }
    }

    public void OnCustomizationRequested(WidgetCustomizationRequestedArgs customizationRequestedArgs)
    {
        var widgetContext = customizationRequestedArgs.WidgetContext;
        var widgetId = widgetContext?.Id;
        ProviderLog.Info($"OnCustomizationRequested id={widgetId} size={widgetContext?.Size}");

        if (widgetId is null)
        {
            return;
        }

        UpdateWidgetState(
            widgetId,
            state =>
            {
                state.InCustomization = true;
                if (string.IsNullOrWhiteSpace(state.SelectedDriveName))
                {
                    state.SelectedDriveName = NormalizeDriveName(customizationRequestedArgs.CustomState);
                }
            },
            "Entered customization");
    }

    public void Dispose()
    {
        lock (_stateGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _telemetryDesired = false;
            _widgets.Clear();
            _sentTemplates.Clear();
        }

        _idleTimer.Dispose();
        _telemetryClient.SnapshotReceived -= OnSnapshotReceived;
        _telemetryClient.ConnectionChanged -= OnConnectionChanged;
        _telemetryClient.Dispose();
    }

    private void RecoverWidgets()
    {
        try
        {
            var manager = WidgetManager.GetDefault();
            var widgetInfos = manager.GetWidgetInfos();
            var recovered = 0;

            foreach (var widgetInfo in widgetInfos)
            {
                var context = widgetInfo.WidgetContext;
                if (context is null)
                {
                    continue;
                }

                if (!string.Equals(context.DefinitionId, DefinitionId, StringComparison.Ordinal))
                {
                    TryDeleteWidget(context.Id);
                    continue;
                }

                lock (_stateGate)
                {
                    if (!_widgets.ContainsKey(context.Id))
                    {
                        _widgets[context.Id] = new WidgetState
                        {
                            Id = context.Id,
                            DefinitionId = context.DefinitionId,
                            IsActive = false,
                            Size = context.Size,
                            SelectedDriveName = NormalizeDriveName(widgetInfo.CustomState),
                        };
                        recovered++;
                    }
                }
            }

            ProviderLog.Info($"Recovered {recovered} pinned widget(s)");
        }
        catch (Exception ex)
        {
            ProviderLog.Error("Widget recovery failed", ex);
        }
    }

    private void UpdateWidgetState(string widgetId, Action<WidgetState> update, string logMessage)
    {
        var found = false;
        lock (_stateGate)
        {
            if (!_disposed && _widgets.TryGetValue(widgetId, out var state))
            {
                update(state);
                _sentTemplates.Remove(widgetId);
                found = true;
            }
        }

        if (found)
        {
            ProviderLog.Info($"{logMessage} for {widgetId}");
            SendUpdate(widgetId);
        }
    }

    private void EnsureTelemetryStarted()
    {
        lock (_stateGate)
        {
            if (_disposed)
            {
                return;
            }

            _telemetryDesired = true;
        }

        try
        {
            _telemetryClient.Start();
        }
        catch (Exception ex)
        {
            ProviderLog.Error("Failed to start telemetry client", ex);
        }
    }

    private void StopTelemetry()
    {
        lock (_stateGate)
        {
            _telemetryDesired = false;
        }

        _telemetryClient.Stop();
    }

    private void OnConnectionChanged(bool connected)
    {
        bool desired;
        lock (_stateGate)
        {
            desired = _telemetryDesired && !_disposed;
        }

        if (!desired)
        {
            return;
        }

        if (connected)
        {
            ProviderLog.Info("Telemetry pipe connected");
            var current = Volatile.Read(ref _latestState);
            if (current is null || current.Snapshot.Status != TelemetryStatus.Ok)
            {
                Volatile.Write(ref _latestState, _historyTracker.Update(TelemetrySnapshot.Starting()));
            }
        }
        else
        {
            ProviderLog.Info("Telemetry pipe disconnected");
            Volatile.Write(ref _latestState, _historyTracker.Update(TelemetrySnapshot.Unavailable("Служба мониторинга не запущена")));
        }

        UpdateActiveWidgets();
    }

    private void OnSnapshotReceived(TelemetrySnapshot snapshot)
    {
        var state = _historyTracker.Update(snapshot);

        if (_lastLoggedStatus != snapshot.Status)
        {
            _lastLoggedStatus = snapshot.Status;
            ProviderLog.Info($"Telemetry snapshot v{snapshot.Version}: status={snapshot.Status} drives={state.Drives.Count} message={snapshot.Message}");
        }

        var signature = string.Join("|", state.Drives
            .Select(drive => drive.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
        if (!string.Equals(signature, _lastDriveSignature, StringComparison.Ordinal))
        {
            _lastDriveSignature = signature;
            var summary = string.Join(", ", state.Drives.Select(drive => $"{drive.Name}={drive.TemperatureC}"));
            ProviderLog.Info($"Drives available ({state.Drives.Count}): {summary}");
        }

        Volatile.Write(ref _latestState, state);
        UpdateActiveWidgets();
    }

    private void UpdateActiveWidgets()
    {
        List<string> activeIds;
        lock (_stateGate)
        {
            if (_disposed)
            {
                return;
            }

            activeIds = _widgets.Values
                .Where(widget => widget.IsActive)
                .Select(widget => widget.Id)
                .ToList();
        }

        foreach (var widgetId in activeIds)
        {
            SendUpdate(widgetId);
        }
    }

    private void SendUpdate(string widgetId)
    {
        string? selectedDriveName;
        bool inCustomization;
        lock (_stateGate)
        {
            if (_disposed || !_widgets.TryGetValue(widgetId, out var widget))
            {
                return;
            }

            selectedDriveName = widget.SelectedDriveName;
            inCustomization = widget.InCustomization;
        }

        var state = Volatile.Read(ref _latestState);
        var payload = inCustomization
            ? AdaptiveCardBuilder.BuildCustomization(state, selectedDriveName)
            : AdaptiveCardBuilder.Build(state, selectedDriveName);
        var options = new WidgetUpdateRequestOptions(widgetId)
        {
            Data = payload.Data,
            CustomState = selectedDriveName ?? string.Empty,
            IsPlaceholderContent = false,
        };

        lock (_updateGate)
        {
            try
            {
                // Шаблон карточки не меняется между обновлениями данных — шлём его только
                // при первом обновлении/активации, смене режима или шаблона.
                if (!_sentTemplates.TryGetValue(widgetId, out var sentTemplate) ||
                    !string.Equals(sentTemplate, payload.Template, StringComparison.Ordinal))
                {
                    options.Template = payload.Template;
                    _sentTemplates[widgetId] = payload.Template;
                }

                WidgetManager.GetDefault().UpdateWidget(options);
            }
            catch (Exception ex)
            {
                ProviderLog.Error($"UpdateWidget failed for {widgetId}", ex);
            }
        }
    }

    private static string? ParseDriveName(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(data);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("drive", out var drive) &&
                drive.ValueKind == JsonValueKind.String)
            {
                return NormalizeDriveName(drive.GetString());
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static bool TryParseDriveSelection(string? data, out string? driveName)
    {
        driveName = null;
        if (string.IsNullOrWhiteSpace(data))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(data);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("drive", out var drive) &&
                drive.ValueKind == JsonValueKind.String)
            {
                var value = drive.GetString();
                driveName = string.IsNullOrWhiteSpace(value) ||
                           string.Equals(value.Trim(), "auto", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : value.Trim();
                return true;
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    private static bool IsExitCustomizationAnalytics(string? analyticsJson)
    {
        if (string.IsNullOrWhiteSpace(analyticsJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(analyticsJson);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("interactionKind", out var kind) &&
                kind.ValueKind == JsonValueKind.String)
            {
                return string.Equals(kind.GetString(), "exitCustomization", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    private static string? NormalizeDriveName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    private void CancelIdleShutdown()
    {
        try
        {
            _idleTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void OnIdleTimer()
    {
        bool shouldShutdown;
        lock (_stateGate)
        {
            shouldShutdown = !_disposed && _widgets.Count == 0;
        }

        if (shouldShutdown)
        {
            ProviderLog.Info("No pinned widgets remain; requesting shutdown");
            ProviderLifetime.RequestShutdown();
        }
    }

    private static void TryDeleteWidget(string widgetId)
    {
        try
        {
            WidgetManager.GetDefault().DeleteWidget(widgetId);
        }
        catch (Exception ex)
        {
            ProviderLog.Error("DeleteWidget cleanup failed", ex);
        }
    }

    private sealed class WidgetState
    {
        public required string Id { get; init; }
        public required string DefinitionId { get; init; }
        public bool IsActive { get; set; }
        public WidgetSize Size { get; set; }
        public string? SelectedDriveName { get; set; }
        public bool InCustomization { get; set; }
    }
}
