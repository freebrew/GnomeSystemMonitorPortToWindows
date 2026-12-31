using System.Globalization;

namespace SystemMonitor.Services;

internal static class ByteFormatter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Format(double bytes)
    {
        var unit = 0;
        while (bytes >= 1024 && unit < Units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        return string.Create(CultureInfo.CurrentCulture, $"{bytes:F2} {Units[unit]}");
    }
}
