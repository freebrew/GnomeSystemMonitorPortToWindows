using System;
using System.Diagnostics;
using System.IO;

namespace SystemMonitor.Services;

/// <summary>Error log in %LOCALAPPDATA%\SystemMonitor, capped so it cannot grow without limit.</summary>
internal static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly object Sync = new();
    private static string? _lastEntry;

    /// <summary>Settable so that tests do not write to the real log.</summary>
    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SystemMonitor",
        "error.log");

    public static void Error(string message, Exception? exception = null)
    {
        var entry = exception is null ? message : $"{message}: {exception}";
        Debug.WriteLine(entry);

        lock (Sync)
        {
            // A failure that repeats every tick is written once.
            if (entry == _lastEntry)
            {
                return;
            }

            _lastEntry = entry;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                {
                    File.Delete(FilePath);
                }

                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {entry}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Could not write the log file: {ex.Message}");
            }
        }
    }
}
