using System.IO;
using System.Runtime.CompilerServices;
using SystemMonitor.Services;

namespace SystemMonitor.Tests;

internal static class TestLog
{
    [ModuleInitializer]
    public static void Redirect() =>
        Log.FilePath = Path.Combine(Path.GetTempPath(), "SystemMonitor.Tests", "error.log");
}
