using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace DriveTemperature.WidgetProvider;

[ComImport]
[ComVisible(false)]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[Guid("00000001-0000-0000-C000-000000000046")]
internal interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);

    [PreserveSig]
    int LockServer(bool fLock);
}

internal static class NativeMethods
{
    [DllImport("ole32.dll")]
    public static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
        [MarshalAs(UnmanagedType.IUnknown)] object pUnk,
        uint dwClsContext,
        uint flags,
        out uint lpdwRegister);

    [DllImport("ole32.dll")]
    public static extern int CoRevokeClassObject(uint dwRegister);
}

[ComVisible(true)]
internal sealed class WidgetProviderFactory<T> : IClassFactory
    where T : IWidgetProvider2, new()
{
    private const int ClassENoAggregation = -2147221232;
    private const int ENoInterface = unchecked((int)0x80004002);
    private static readonly Guid IidUnknown = new("00000000-0000-0000-c000-000000000046");

    public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
    {
        ppvObject = IntPtr.Zero;

        if (pUnkOuter != IntPtr.Zero)
        {
            return ClassENoAggregation;
        }

        if (riid != typeof(IWidgetProvider).GUID &&
            riid != typeof(IWidgetProvider2).GUID &&
            riid != IidUnknown)
        {
            return ENoInterface;
        }

        try
        {
            // CCW строится по IWidgetProvider2, иначе хост не может получить IWidgetProvider2
            // и кастомизация виджета молча не работает.
            ppvObject = MarshalInspectable<IWidgetProvider2>.FromManaged(new T());
            return 0;
        }
        catch (Exception ex)
        {
            ProviderLog.Error("CreateInstance failed", ex);
            return Marshal.GetHRForException(ex);
        }
    }

    int IClassFactory.LockServer(bool fLock) => 0;
}
