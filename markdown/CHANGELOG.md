# Version history

## [1.2.0](https://github.com/freebrew/GnomeSystemMonitorPortToWindows/releases/tag/v1.2.0) - 2026-12-31

- New popup layout that never scrolls: a compact view with all metrics at once, and an expanded two-column view
- The Settings window is smaller and no longer scrolls
- Added an NPU graph and taskbar button on PCs with a neural processing unit

## [1.1.0](https://github.com/freebrew/GnomeSystemMonitorPortToWindows/releases/tag/v1.1.0) - 2026-12-31

First release with a ready-to-run download.

- Fixed: the popup opened off screen when display scaling was above 100%
- Fixed: clicking the tray icon could not close the popup
- Fixed: Alt+F4 on the popup left an invisible process running
- Fixed: "Start with Windows" in the tray menu did nothing, and wrote an empty path in single-file builds
- Fixed: the "Show ..." settings had no effect; added Show GPU
- Fixed: GPU memory always read zero; GPU usage ignored all but one process per engine
- Fixed: high CPU use from reading GPU counters one at a time
- Fixed: a debug log was written to the Desktop and grew without limit
- Removed: the unused overlay window, D3DKMT monitor and "Reset Overlay Position" menu item
- Moved to .NET 10; added an installer, unit tests and an application icon

## [1.0.0](https://github.com/freebrew/GnomeSystemMonitorPortToWindows/releases/tag/v1.0.0) - 2026-01-26

Initial version, source only.

- CPU, memory, network, disk and GPU monitoring with live graphs
- Tray icon, popup window, taskbar graph icons and settings
- Removed before release: the benchmark mode and the GPU selector (the GPU is picked automatically)
