# System Monitor for Windows 11

A taskbar system monitor inspired by the [GNOME Shell system monitor applet](https://github.com/paradoxxxzero/gnome-shell-system-monitor-applet). It is a new WPF application, not a port of the applet's code.

## Download

**[Get the latest release](https://github.com/freebrew/GnomeSystemMonitorPortToWindows/releases/latest)** and run `SystemMonitor.exe`. Nothing to compile or install. 64-bit Windows 10 (1809 or later) or Windows 11.

The program is not code-signed, so SmartScreen may warn the first time: choose **More info**, then **Run anyway**.

## Features

- Live graphs for CPU, memory, network, disk, GPU and, on PCs that have one, NPU
- One taskbar button per metric, with a small live graph as its icon and a larger one as its thumbnail
- Tray icon with a popup showing every graph at once, without scrolling, in a compact or expanded view
- Settings: update interval (1-10 seconds), which metrics to show, start with Windows

The GPU card follows whichever adapter is busiest and shows its name and dedicated memory use.

## Requirements

| To | You need |
| --- | --- |
| Run the built `SystemMonitor.exe` | Windows 10 1809 or later, or Windows 11. Nothing else; .NET is inside the file. |
| Build it | The .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`) and internet access for NuGet |

NuGet packages, restored automatically:

- `Hardcodet.NotifyIcon.Wpf` (tray icon)
- `LiveChartsCore.SkiaSharpView.WPF` (charts; brings in SkiaSharp)

## Install from source

```powershell
git clone https://github.com/freebrew/GnomeSystemMonitorPortToWindows.git
cd GnomeSystemMonitorPortToWindows
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

This builds the app, copies it to `%LOCALAPPDATA%\Programs\SystemMonitor\SystemMonitor.exe`, adds a Start menu shortcut and starts it. Add `-StartWithWindows` to launch it at sign-in, or `-Uninstall` to remove it.

## Usage

- Left-click the tray icon to show or hide the popup
- The arrow button at the top of the popup switches between compact and expanded view; the choice is remembered
- Right-click it for Open, Settings, Start with Windows and Exit

## Development

```powershell
dotnet build -c Release          # warnings are errors
dotnet test -c Release
dotnet run --project SystemMonitor
```

To build the standalone executable without installing:

```powershell
dotnet publish SystemMonitor -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

It is written to `SystemMonitor\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\SystemMonitor.exe`.

### Layout

```
SystemMonitor/
  Models/        metrics and settings data
  Services/      sampling, GPU aggregation, settings, startup, logging
  Interop/       Windows API calls (performance counters, DXGI, window placement, taskbar)
  Rendering/     chart setup and taskbar graphs
  Controls/      metric card and card layout
  Styles/        dark theme
  *.xaml         popup, settings and taskbar windows
SystemMonitor.Tests/   unit tests
install.ps1            build and install for the current user
```

### Where the numbers come from

| Metric | Source |
| --- | --- |
| CPU | `Processor Information(_Total)\% Processor Time` |
| Memory | `GlobalMemoryStatusEx` |
| Network | `Network Interface(*)\Bytes Received/sec` and `Bytes Sent/sec`, loopback excluded |
| Disk | `PhysicalDisk(_Total)` read and write bytes per second; busy time is 100 minus `% Idle Time` |
| GPU | `GPU Engine(*)\Utilization Percentage`, summed per engine across processes, busiest engine shown; `GPU Adapter Memory(*)\Dedicated Usage`; adapter names and types from the graphics kernel (D3DKMT) |
| NPU | The same counters for the compute-only adapter, with `Shared Usage` for memory. The card appears only if Windows reports an NPU (Windows 10 2004 or later) |

## Files

- Settings: `%APPDATA%\SystemMonitor\settings.json`
- Error log: `%LOCALAPPDATA%\SystemMonitor\error.log`

```json
{
  "UpdateInterval": 1,
  "ShowCpu": true,
  "ShowMemory": true,
  "ShowNetwork": true,
  "ShowDisk": true,
  "ShowGpu": true,
  "ShowNpu": true,
  "ExpandedView": false
}
```

## Troubleshooting

If values stay at zero, check the error log. If it reports unavailable performance counters, rebuild them from an administrator prompt with `lodctr /R`.

## Known limitations

- Clicking one of the metric taskbar buttons does not open the popup; use the tray icon.
- The theme is dark only.

## Credits

Inspired by the [GNOME Shell system monitor applet](https://github.com/paradoxxxzero/gnome-shell-system-monitor-applet) by paradoxxxzero.

## License

GPL-3.0. See [LICENSE](LICENSE).

## Version history

See [markdown/CHANGELOG.md](markdown/CHANGELOG.md).
