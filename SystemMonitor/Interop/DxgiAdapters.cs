using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SystemMonitor.Interop;

/// <summary>Maps the adapter LUIDs used by the GPU performance counters to adapter names.</summary>
internal static class DxgiAdapters
{
    /// <summary>Keys match the counter instance format, e.g. <c>luid_0x00000000_0x0001375E</c>.</summary>
    public static Dictionary<string, string> GetNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var factoryId = typeof(IDXGIFactory1).GUID;
        if (CreateDXGIFactory1(ref factoryId, out var factory) != 0)
        {
            return names;
        }

        try
        {
            for (uint index = 0; factory.EnumAdapters1(index, out var adapter) == 0; index++)
            {
                try
                {
                    if (adapter.GetDesc1(out var description) == 0)
                    {
                        var key = string.Create(
                            CultureInfo.InvariantCulture,
                            $"luid_0x{description.LuidHigh:X8}_0x{description.LuidLow:X8}");
                        names[key] = description.Description;
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }

        return names;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId, out IDXGIFactory1 factory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public UIntPtr DedicatedVideoMemory;
        public UIntPtr DedicatedSystemMemory;
        public UIntPtr SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    // COM calls go by vtable position, so the unused slots must stay declared and in order.
    [ComImport]
    [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();
        void EnumAdapters();
        void MakeWindowAssociation();
        void GetWindowAssociation();
        void CreateSwapChain();
        void CreateSoftwareAdapter();

        [PreserveSig]
        int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);
    }

    [ComImport]
    [Guid("29038f61-3839-4626-91fd-086879011a05")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();
        void EnumOutputs();
        void GetDesc();
        void CheckInterfaceSupport();

        [PreserveSig]
        int GetDesc1(out AdapterDescription description);
    }
}
