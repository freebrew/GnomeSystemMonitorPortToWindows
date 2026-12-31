using System;
using System.IO;
using SystemMonitor.Models;
using SystemMonitor.Services;
using Xunit;

namespace SystemMonitor.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "SystemMonitor.Tests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void SavedSettingsRoundTrip()
    {
        var service = new SettingsService(SettingsPath);

        Assert.True(service.Save(new AppSettings { UpdateInterval = 4, ShowGpu = false, ExpandedView = true }));
        var loaded = service.Load();

        Assert.Equal(4, loaded.UpdateInterval);
        Assert.False(loaded.ShowGpu);
        Assert.True(loaded.ExpandedView);
        Assert.True(loaded.ShowCpu);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(9999, 10)]
    public void OutOfRangeIntervalIsClamped(int stored, int expected)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, $$"""{ "UpdateInterval": {{stored}} }""");

        Assert.Equal(expected, new SettingsService(SettingsPath).Load().UpdateInterval);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public void UnreadableFileGivesDefaults(string content)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, content);

        Assert.Equal(1, new SettingsService(SettingsPath).Load().UpdateInterval);
    }

    [Fact]
    public void SettingsFileFromVersionOneStillLoads()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            SettingsPath,
            """{ "StartWithWindows": true, "UpdateInterval": 2, "ShowDisk": false, "Theme": "Dark", "PreferredGpuLuid": "" }""");

        var loaded = new SettingsService(SettingsPath).Load();

        Assert.Equal(2, loaded.UpdateInterval);
        Assert.False(loaded.ShowDisk);
    }
}
