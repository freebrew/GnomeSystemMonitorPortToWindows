using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SystemMonitor.Services;

namespace SystemMonitor.Interop;

/// <summary>
/// A Windows performance counter (PDH) query. One <see cref="Collect"/> call samples every counter,
/// wildcard counters pick up new instances automatically, and the English counter paths work on
/// every display language.
/// </summary>
internal sealed class PdhQuery : IDisposable
{
    private const uint FormatDouble = 0x00000200;
    private const uint FormatNoCap100 = 0x00008000;
    private const uint StatusMoreData = 0x800007D2;
    private const uint ValidData = 0;
    private const uint NewData = 1;

    private IntPtr _query;

    public PdhQuery()
    {
        var status = PdhOpenQueryW(null, IntPtr.Zero, out _query);
        if (status != 0)
        {
            throw new InvalidOperationException($"PdhOpenQuery failed with 0x{status:X8}.");
        }
    }

    /// <summary>Adds a counter. Returns <see cref="IntPtr.Zero"/> when this PC does not have it.</summary>
    public IntPtr TryAdd(string englishPath)
    {
        var status = PdhAddEnglishCounterW(_query, englishPath, IntPtr.Zero, out var counter);
        if (status == 0)
        {
            return counter;
        }

        Log.Error($"Performance counter unavailable (0x{status:X8}): {englishPath}");
        return IntPtr.Zero;
    }

    public void Collect()
    {
        var status = PdhCollectQueryData(_query);
        if (status != 0)
        {
            Log.Error($"PdhCollectQueryData failed with 0x{status:X8}.");
        }
    }

    /// <summary>Reads a single-instance counter; 0 until two samples exist.</summary>
    public static double Read(IntPtr counter)
    {
        if (counter == IntPtr.Zero)
        {
            return 0;
        }

        var status = PdhGetFormattedCounterValue(counter, FormatDouble | FormatNoCap100, IntPtr.Zero, out var value);
        return status == 0 && value.Status is ValidData or NewData ? value.Value : 0;
    }

    /// <summary>Reads every instance of a wildcard counter.</summary>
    public static List<(string Instance, double Value)> ReadAll(IntPtr counter)
    {
        var results = new List<(string, double)>();
        if (counter == IntPtr.Zero)
        {
            return results;
        }

        uint size = 0;
        var status = PdhGetFormattedCounterArrayW(counter, FormatDouble | FormatNoCap100, ref size, out _, IntPtr.Zero);

        // Instances can appear between asking for the size and reading, so allow a few tries.
        for (var attempt = 0; attempt < 3 && status == StatusMoreData; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(checked((int)size));
            try
            {
                status = PdhGetFormattedCounterArrayW(counter, FormatDouble | FormatNoCap100, ref size, out var count, buffer);
                if (status == 0)
                {
                    CopyItems(buffer, count, results);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return results;
    }

    private static void CopyItems(IntPtr buffer, uint count, List<(string Instance, double Value)> results)
    {
        var itemSize = Marshal.SizeOf<CounterItem>();
        for (var i = 0; i < count; i++)
        {
            var item = Marshal.PtrToStructure<CounterItem>(buffer + (i * itemSize));
            if (item.Value.Status is ValidData or NewData)
            {
                results.Add((Marshal.PtrToStringUni(item.Name) ?? string.Empty, item.Value.Value));
            }
        }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero)
        {
            _ = PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public IntPtr Name;
        public CounterValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string counterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr buffer);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
