using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;

namespace DriveTemperature.WidgetProvider;

[ComVisible(true)]
[ClassInterface(ClassInterfaceType.None)]
[Guid(ClassId)]
public sealed class WidgetProvider : IWidgetProvider, IWidgetProvider2, IWidgetProviderAnalytics
{
    public const string ClassId = "B7E3D9A1-5C42-4F86-9A1D-2E7F6C8B4D30";

    public void CreateWidget(WidgetContext widgetContext) =>
        Safe(() => WidgetHostController.Instance.CreateWidget(widgetContext));

    public void DeleteWidget(string widgetId, string customState) =>
        Safe(() => WidgetHostController.Instance.DeleteWidget(widgetId, customState));

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs) =>
        Safe(() => WidgetHostController.Instance.OnActionInvoked(actionInvokedArgs));

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs) =>
        Safe(() => WidgetHostController.Instance.OnWidgetContextChanged(contextChangedArgs));

    public void Activate(WidgetContext widgetContext) =>
        Safe(() => WidgetHostController.Instance.Activate(widgetContext));

    public void Deactivate(string widgetId) =>
        Safe(() => WidgetHostController.Instance.Deactivate(widgetId));

    // Явная реализация: без неё вызов хоста по IWidgetProvider2 не доходит до управляемого кода.
    void IWidgetProvider2.OnCustomizationRequested(WidgetCustomizationRequestedArgs customizationRequestedArgs) =>
        Safe(() => WidgetHostController.Instance.OnCustomizationRequested(customizationRequestedArgs));

    void IWidgetProviderAnalytics.OnAnalyticsInfoReported(WidgetAnalyticsInfoReportedArgs analyticsInfoReportedArgs) =>
        Safe(() => WidgetHostController.Instance.OnAnalyticsInfoReported(analyticsInfoReportedArgs));

    private static void Safe(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ProviderLog.Error("Widget provider callback failed", ex);
        }
    }
}
