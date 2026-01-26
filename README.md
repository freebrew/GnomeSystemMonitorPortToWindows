# System Monitor for Windows 11

A modern Windows 11 taskbar system monitor inspired by the [Gnome Shell System Monitor Applet](https://github.com/paradoxxxzero/gnome-shell-system-monitor-applet).

## Features

- **Real-time Monitoring**: Track CPU, Memory, Network, Disk, and GPU usage with live graphs
- **System Tray Integration**: Minimalist taskbar icon with popup window
- **Beautiful UI**: Modern Windows 11-style dark theme interface
- **Configurable**: Customize update intervals and display options
- **Lightweight**: Minimal resource usage
- **Auto-start**: Optional Windows startup integration

## Screenshots

The application displays real-time graphs for:
- **CPU Usage**: Processor utilization percentage
- **Memory Usage**: RAM consumption with detailed statistics
- **Network Activity**: Download and upload speeds
- **Disk I/O**: Read and write speeds
- **GPU Usage**: Graphics processor utilization (NVIDIA, AMD, Intel)

## Requirements

- Windows 10/11
- .NET 8.0 Runtime or SDK

## Installation

### Option 1: Build from Source

1. **Clone the repository**
   ```bash
   git clone https://github.com/freebrew/GnomeSystemMonitorPortToWindows.git
   cd GnomeSystemMonitorPortToWindows
   ```

2. **Build the project**
   ```bash
   dotnet restore
   dotnet build --configuration Release
   ```

3. **Run the application**
   ```bash
   dotnet run --project SystemMonitor
   ```

### Option 2: Release Binary

Download the latest release from the Releases page and run `SystemMonitor.exe`.

## Usage

### First Launch
- The application starts minimized in the system tray
- Look for the System Monitor icon in your taskbar notification area

### Opening the Monitor
- **Left-click** the tray icon to toggle the monitor window
- **Right-click** for the context menu with options:
  - Open
  - Settings
  - Start with Windows
  - Exit

### Settings
Configure the application through the Settings window:
- **Start with Windows**: Enable/disable auto-start on system boot
- **Update Interval**: Set refresh rate (1-10 seconds)
- **Display Options**: Toggle individual metrics visibility

## Building for Distribution

To create a standalone executable:

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The output will be in `SystemMonitor/bin/Release/net8.0-windows/win-x64/publish/`

## Architecture

### Project Structure
```
SystemMonitor/
├── Models/                    # Data models
│   ├── SystemMetrics.cs       # Metrics data structure
│   ├── AppSettings.cs         # Application settings
│   └── GpuAdapterOption.cs    # GPU adapter selection model
├── Services/                  # Business logic
│   ├── SystemMetricsService.cs    # Performance counter management
│   ├── SettingsService.cs         # Settings persistence
│   └── D3DKMTGpuMonitor.cs        # GPU monitoring via D3DKMT API
├── Styles/                    # UI themes
│   └── DarkTheme.xaml         # Dark theme resources
├── Resources/                 # Icons and assets
├── MainWindow.xaml            # Main popup UI with charts
├── SettingsWindow.xaml        # Settings UI
├── TaskbarGraphWindow.xaml    # Taskbar mini-chart icons
├── TaskbarHostWindow.xaml     # Taskbar thumbnail host
└── App.xaml                   # Application entry point
```

### Key Technologies
- **WPF**: User interface framework
- **LiveCharts2**: Real-time charting library (SkiaSharp)
- **Performance Counters**: System metrics collection
- **NotifyIcon**: System tray integration

## Performance Counters Used

- `Processor\% Processor Time\_Total` - CPU usage
- `Memory\Available MBytes` - Available RAM
- `Network Interface\Bytes Received/sec` - Network download
- `Network Interface\Bytes Sent/sec` - Network upload
- `PhysicalDisk\Disk Read Bytes/sec` - Disk read speed
- `PhysicalDisk\Disk Write Bytes/sec` - Disk write speed
- `GPU Engine\Utilization Percentage` - GPU usage per engine

## Configuration

Settings are stored in: `%APPDATA%\SystemMonitor\settings.json`

Default configuration:
```json
{
  "StartWithWindows": false,
  "UpdateInterval": 1,
  "ShowCpu": true,
  "ShowMemory": true,
  "ShowNetwork": true,
  "ShowDisk": true,
  "PreferredGpuLuid": "",
  "Theme": "Dark"
}
```

## Troubleshooting

### Performance counters not working
- Run the application as Administrator (first time only)
- Rebuild performance counters:
  ```bash
  lodctr /R
  ```

### Application doesn't start with Windows
- Check the Settings window and re-enable "Start with Windows"
- Verify registry entry at: `HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`

### High CPU usage
- Increase the update interval in Settings
- Disable metrics you don't need

## Contributing

Contributions are welcome! Please feel free to submit pull requests or open issues.

## Credits

Inspired by the excellent [Gnome Shell System Monitor Applet](https://github.com/paradoxxxzero/gnome-shell-system-monitor-applet) by paradoxxxzero.

## License

GPL-3.0 License - See LICENSE file for details

## Changelog

### Version 1.0.0
- Initial release
- Real-time CPU, Memory, Network, Disk, and GPU monitoring
- GPU adapter selection (NVIDIA, AMD, Intel support)
- Taskbar mini-chart icons with live graphs
- System tray integration
- Settings management
- Auto-start support
- Dark theme UI
