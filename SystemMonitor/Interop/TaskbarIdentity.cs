using System;
using System.Runtime.InteropServices;
using SystemMonitor.Services;

namespace SystemMonitor.Interop;

/// <summary>Gives a window its own AppUserModelID so it gets a separate taskbar button.</summary>
internal static class TaskbarIdentity
{
    private const ushort VariantTypeUnicodeString = 31;

    public static void SetAppUserModelId(IntPtr window, string appUserModelId)
    {
        var storeId = typeof(IPropertyStore).GUID;
        var result = SHGetPropertyStoreForWindow(window, ref storeId, out var store);
        if (result != 0)
        {
            Log.Error($"SHGetPropertyStoreForWindow failed with 0x{result:X8}.");
            return;
        }

        var value = new PropVariant
        {
            VariantType = VariantTypeUnicodeString,
            Pointer = Marshal.StringToCoTaskMemUni(appUserModelId),
        };
        try
        {
            var key = new PropertyKey { FormatId = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), PropertyId = 5 };
            result = store.SetValue(ref key, ref value);
            if (result == 0)
            {
                result = store.Commit();
            }

            if (result != 0)
            {
                Log.Error($"Setting the taskbar identity failed with 0x{result:X8}.");
            }
        }
        finally
        {
            _ = PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr window, ref Guid interfaceId, out IPropertyStore store);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort VariantType;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public IntPtr Pointer;
        public IntPtr Padding;
    }

    // COM calls go by vtable position, so the unused slots must stay declared and in order.
    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue();

        [PreserveSig]
        int SetValue(ref PropertyKey key, ref PropVariant value);

        [PreserveSig]
        int Commit();
    }
}
