namespace WidgetDock.Services;

/// <summary>
/// Master volume, mute and the device name, through Core Audio. Hand-written
/// COM interop keeps the app free of an audio library dependency.
/// </summary>
public sealed class AudioService
{
    public float Volume
    {
        get => WithEndpoint(CoreAudio.DataFlow.Render, v =>
        {
            v.GetMasterVolumeLevelScalar(out float level);
            return level;
        }, 0f);
        set => WithEndpoint(CoreAudio.DataFlow.Render, v =>
        {
            v.SetMasterVolumeLevelScalar(Math.Clamp(value, 0f, 1f), Guid.Empty);
            return 0f;
        }, 0f);
    }

    public bool IsMuted
    {
        get => WithEndpoint(CoreAudio.DataFlow.Render, v =>
        {
            v.GetMute(out bool muted);
            return muted;
        }, false);
        set => WithEndpoint(CoreAudio.DataFlow.Render, v =>
        {
            v.SetMute(value, Guid.Empty);
            return false;
        }, false);
    }

    public bool IsMicrophoneMuted
    {
        get => WithEndpoint(CoreAudio.DataFlow.Capture, v =>
        {
            v.GetMute(out bool muted);
            return muted;
        }, false);
        set => WithEndpoint(CoreAudio.DataFlow.Capture, v =>
        {
            v.SetMute(value, Guid.Empty);
            return false;
        }, false);
    }

    public bool HasMicrophone => CoreAudio.HasEndpoint(CoreAudio.DataFlow.Capture);

    public string OutputDeviceName =>
        CoreAudio.GetDeviceName(CoreAudio.DataFlow.Render) ?? "Speakers";

    private static T WithEndpoint<T>(CoreAudio.DataFlow flow, Func<CoreAudio.IAudioEndpointVolume, T> action, T fallback)
    {
        CoreAudio.IAudioEndpointVolume? volume = null;
        try
        {
            volume = CoreAudio.GetEndpointVolume(flow);
            return volume is null ? fallback : action(volume);
        }
        catch (COMException) { return fallback; }
        finally { if (volume is not null) Marshal.ReleaseComObject(volume); }
    }
}

internal static class CoreAudio
{
    public enum DataFlow { Render = 0, Capture = 1 }
    private const int ERole_Multimedia = 1;

    public static IAudioEndpointVolume? GetEndpointVolume(DataFlow flow)
    {
        IMMDevice? device = GetDefaultDevice(flow);
        if (device is null) return null;

        try
        {
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 1 /* CLSCTX_INPROC_SERVER */, IntPtr.Zero, out object obj);
            return (IAudioEndpointVolume)obj;
        }
        catch (COMException) { return null; }
        finally { Marshal.ReleaseComObject(device); }
    }

    public static bool HasEndpoint(DataFlow flow)
    {
        var device = GetDefaultDevice(flow);
        if (device is null) return false;
        Marshal.ReleaseComObject(device);
        return true;
    }

    public static string? GetDeviceName(DataFlow flow)
    {
        IMMDevice? device = GetDefaultDevice(flow);
        if (device is null) return null;

        try
        {
            device.OpenPropertyStore(0 /* STGM_READ */, out IPropertyStore store);
            try
            {
                var key = PKEY_Device_FriendlyName;
                store.GetValue(ref key, out PROPVARIANT value);
                try
                {
                    return value.vt == 31 /* VT_LPWSTR */
                        ? Marshal.PtrToStringUni(value.pointerValue)
                        : null;
                }
                finally { PropVariantClear(ref value); }
            }
            finally { Marshal.ReleaseComObject(store); }
        }
        catch (COMException) { return null; }
        finally { Marshal.ReleaseComObject(device); }
    }

    private static IMMDevice? GetDefaultDevice(DataFlow flow)
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCoClass();
            try
            {
                int hr = enumerator.GetDefaultAudioEndpoint((int)flow, ERole_Multimedia, out IMMDevice device);
                return hr == 0 ? device : null;
            }
            finally { Marshal.ReleaseComObject(enumerator); }
        }
        catch (COMException) { return null; }
        catch (InvalidCastException) { return null; }
    }

    // ------------------------------------------------------------ interop

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPERTYKEY { public Guid formatId; public int propertyId; }

    private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new()
    {
        formatId = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
        propertyId = 14
    };

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPVARIANT
    {
        public ushort vt;
        public ushort reserved1, reserved2, reserved3;
        public IntPtr pointerValue;
        public IntPtr pointerValue2;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PROPVARIANT pvar);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorCoClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice(string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, Guid eventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, Guid eventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, Guid eventContext);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, Guid eventContext);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, Guid eventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
        [PreserveSig] int VolumeStepUp(Guid eventContext);
        [PreserveSig] int VolumeStepDown(Guid eventContext);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float minDb, out float maxDb, out float incrementDb);
    }
}
