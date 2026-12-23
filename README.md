# NetPulse Monitor

Lightweight, zero-dependency Windows 10/11 taskbar internet speed monitor written in C# (.NET 8 WinForms + Win32 P/Invoke).

## Features
- **Accurate Kernel Counter Engine**: Uses `GetIfTable2` (`iphlpapi.dll`) with exact `Stopwatch` delta timing (`bytesDelta / elapsedSeconds`) and graceful fallback to `NetworkInterface.GetIPStatistics()`.
- **Smart Virtual Adapter Filtering**: Excludes Loopback, Hyper-V, WSL, Docker, Teredo, VirtualBox, VMware, filter interfaces, and virtual VPN adapters to prevent double-counting.
- **Two Display Modes**:
  - **Taskbar-Docked**: Snaps cleanly beside the Windows system tray/clock (`Shell_TrayWnd` / `TrayNotifyWnd`).
  - **Floating Pill**: Draggable dark pill anywhere on screen with optional click-through mode (`WS_EX_TRANSPARENT`).
- **Dark Glassmorphic Dashboard**: Hover or click the speed overlay to see a rolling 60-second Download/Upload sparkline, today's & session data usage, active adapter name, local IPv4 address, and live ping latency.
- **Auto-Hide on Fullscreen**: Automatically hides during fullscreen games, presentations, or borderless fullscreen video.
- **Persistence**: Settings and daily data usage are stored atomically in `%AppData%\NetPulseMonitor\config.json` (auto-resets daily at midnight).
- **Zero External NuGet Packages**: Pure built-in .NET 8 + Win32 P/Invoke.

## Build Locally (Windows or Cross-Platform with .NET 8 SDK)
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableWindowsTargeting=true
```
Output executable:
`bin/Release/net8.0-windows/win-x64/publish/NetPulseMonitor.exe`

## Build via GitHub Actions
1. Push this folder to a GitHub repository.
2. Open the **Actions** tab and run **Build NetPulseMonitor (win-x64)** (or push to `main`).
3. Download the `NetPulseMonitor-win-x64` artifact containing the standalone `NetPulseMonitor.exe`.

## System Tray Menu
- **Show Dashboard**
- **Show in Mbps (Bits)** (toggle between `KB/s` / `MB/s` and `Kbps` / `Mbps`)
- **Taskbar Docked** / **Floating Pill**
- **Click-Through (Floating)**
- **Fast Refresh (500 ms)** (toggle 1000 ms / 500 ms)
- **Live Ping (1.1.1.1)**
- **Auto-Hide in Fullscreen**
- **Reset Position**
- **Start with Windows** (`HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`)
- **Reset Data Usage**
- **Exit**
