using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using SystemMonitor.Services;

namespace SystemMonitor.Interop;

/// <summary>A display, compute or software adapter known to the Windows graphics kernel.</summary>
/// <param name="Key">Matches the performance counter instances, e.g. <c>luid_0x00000000_0x0001375E</c>.</param>
internal sealed record WddmAdapter(string Key, string Name, bool IsNpu, bool IsSoftware);

/// <summary>
/// Lists every adapter, including compute-only ones such as NPUs, which DXGI does not report.
/// </summary>
internal static class WddmAdapters
{
    private const ulong IncludeComputeOnly = 1;
    private const uint QueryAdapterType = 15;
    private const uint QueryDriverDescription = 65;
    private const int DescriptionBytes = 4096 * sizeof(char);

    private const uint SoftwareDeviceFlag = 1u << 2;
    private const uint ComputeOnlyFlag = 1u << 11;

    public static IReadOnlyList<WddmAdapter> Enumerate()
    {
        try
        {
            return Query();
        }
        catch (EntryPointNotFoundException ex)
        {
            // Windows 10 before version 2004: no adapter names and no NPU.
            Log.Error("This version of Windows cannot list adapters", ex);
            return [];
        }
    }

    private static List<WddmAdapter> Query()
    {
        var adapters = new List<WddmAdapter>();

        // The first call asks how many there are, the second fills the array.
        var request = new EnumAdaptersRequest { Filter = IncludeComputeOnly };
        if (D3DKMTEnumAdapters3(ref request) != 0 || request.Count == 0)
        {
            return adapters;
        }

        var itemSize = Marshal.SizeOf<AdapterInfo>();
        request.Adapters = Marshal.AllocHGlobal(itemSize * (int)request.Count);
        try
        {
            if (D3DKMTEnumAdapters3(ref request) != 0)
            {
                return adapters;
            }

            for (var i = 0; i < request.Count; i++)
            {
                var info = Marshal.PtrToStructure<AdapterInfo>(request.Adapters + (i * itemSize));
                try
                {
                    adapters.Add(Describe(info));
                }
                finally
                {
                    var close = new CloseAdapterRequest { Adapter = info.Adapter };
                    _ = D3DKMTCloseAdapter(ref close);
                }
            }

            return adapters;
        }
        finally
        {
            Marshal.FreeHGlobal(request.Adapters);
        }
    }

    private static WddmAdapter Describe(AdapterInfo info)
    {
        var buffer = Marshal.AllocHGlobal(DescriptionBytes);
        try
        {
            Marshal.WriteInt32(buffer, 0);
            var flags = QueryInfo(info.Adapter, QueryAdapterType, buffer, sizeof(uint))
                ? (uint)Marshal.ReadInt32(buffer)
                : 0;

            Marshal.WriteInt32(buffer, 0);
            var name = QueryInfo(info.Adapter, QueryDriverDescription, buffer, DescriptionBytes)
                ? Marshal.PtrToStringUni(buffer) ?? string.Empty
                : string.Empty;

            var isSoftware = (flags & SoftwareDeviceFlag) != 0;
            return new WddmAdapter(
                string.Create(CultureInfo.InvariantCulture, $"luid_0x{info.LuidHigh:X8}_0x{info.LuidLow:X8}"),
                name,
                IsNpu: !isSoftware && (flags & ComputeOnlyFlag) != 0,
                isSoftware);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool QueryInfo(uint adapter, uint type, IntPtr data, int size)
    {
        var request = new QueryAdapterInfoRequest { Adapter = adapter, Type = type, Data = data, Size = (uint)size };
        return D3DKMTQueryAdapterInfo(ref request) == 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EnumAdaptersRequest
    {
        public ulong Filter;
        public uint Count;
        public IntPtr Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterInfo
    {
        public uint Adapter;
        public uint LuidLow;
        public int LuidHigh;
        public uint SourceCount;
        public int PresentRegionsPreferred;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryAdapterInfoRequest
    {
        public uint Adapter;
        public uint Type;
        public IntPtr Data;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CloseAdapterRequest
    {
        public uint Adapter;
    }

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTEnumAdapters3(ref EnumAdaptersRequest request);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfoRequest request);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref CloseAdapterRequest request);
}
