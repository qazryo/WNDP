<div align="center">

<img src="src/WNDP/Assets/wndp-logo.png" width="128" alt="WNDP logo">

# WNDP - Diagnostic Panel

**Windows NT Diagnostic Panel — see what your PC is doing, in one place.**

[![Release](https://img.shields.io/github/v/release/qazryo/WNDP_5.5_GUI_v1?color=2F6FE4)](https://github.com/qazryo/WNDP_5.5_GUI_v1/releases/latest)
![Windows 10 1809+ | 11, x64](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0A3478)
![WinUI 3](https://img.shields.io/badge/UI-WinUI%203-2F6FE4)
![.NET 10](https://img.shields.io/badge/.NET-10-5B93FF)

### [⬇ Download the installer](https://github.com/qazryo/WNDP_5.5_GUI_v1/releases/latest)

</div>

![Live overview](docs/overview.png)

## What's new in WNDP 6

- A new **WinUI 3** interface with a dark, logo-blue theme
- Live CPU, memory, GPU and network graphs
- Every table can be searched and sorted; most can be exported to CSV
- Confirmation before risky actions, and a **Run as administrator** button
- One installer. **PowerShell 7 and a separate .NET runtime are not needed**

## Features

| Area | What you get |
| --- | --- |
| **Overview** | System, processor, memory, graphics, storage, network, security and power details; top CPU and memory processes |
| **Processes** | Live process list, loaded modules, signature check, end process |
| **Applications** | Installed third-party apps, launch without administrator rights |
| **Performance** | Memory pressure, per-processor load, DPC/ISR samplers, benchmark |
| **Network** | DNS latency test and presets, TCP sockets, ARP, hosts file, Wi-Fi, SMB shares |
| **Security** | Security posture, SHA-256 and signature check, firewall rules, users, code integrity log |
| **Storage** | Volumes, disk health, hardware, PCIe and USB, temp file cleanup |
| **Services** | Services, startup entries, scheduled tasks, drivers |
| **Events** | System log, reliability, crash dumps, updates, boot configuration |
| **Power and tools** | Power plans, battery, performance trace, DISM/SFC check |

![Performance page](docs/performance.png)

## Install

1. Download `WNDP-Setup-6.0.0.exe` from [Releases](https://github.com/qazryo/WNDP_5.5_GUI_v1/releases/latest).
2. Run it. The setup wizard is available in Turkish and English.

> [!NOTE]
> The installer is not code-signed, so Windows SmartScreen may warn about an unknown publisher. You can compare the file with `SHA256SUMS.txt` from the same release:
> `Get-FileHash .\WNDP-Setup-6.0.0.exe`

> [!IMPORTANT]
> Changing DNS, controlling services, recording traces and checking Windows files need administrator rights. Read each confirmation before you accept it. These administrator actions have had limited testing in WNDP 6, so please [report problems](https://github.com/qazryo/WNDP_5.5_GUI_v1/issues).

The WNDP 6 interface is in English.

## Build from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
.\installer\build.ps1   # -> dist\WNDP-Setup-<version>.exe
```

| Folder | Contents |
| --- | --- |
| `src/WNDP` | WinUI 3 interface |
| `src/Engine` | Native diagnostics engine (Win32, Registry, WMI, COM) |
| `installer` | Inno Setup script and build script |

## Türkçe

WNDP, bilgisayarınızın durumunu tek yerden gösteren bir Windows tanılama panelidir. 6. sürüm WinUI 3 ile yenilendi: koyu tema, canlı grafikler, aranabilir tablolar ve tek dosyalık kurulum. Kurmak için [Releases](https://github.com/qazryo/WNDP_5.5_GUI_v1/releases/latest) sayfasından `WNDP-Setup-6.0.0.exe` dosyasını indirip çalıştırın. Kurulum sihirbazı Türkçedir; uygulamanın arayüzü İngilizcedir.

## Previous version: WNDP 5.5

The PowerShell edition stays in the root of this repository: [`WNDP_Setup.exe`](WNDP_Setup.exe), `WNDP.exe` and the `WNDP_*` source files. It needs PowerShell 7 and supports Turkish and English. Command line:

```powershell
pwsh -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\WNDP_CLI_v5_5.ps1
```

## Ownership and license

Bu projenin kaynak kodu ve fikri Xudayar'a aittir. | The source code and concept for this project belong to Xudayar.

WNDP 6 is built on Xudayar's [WNTDC](https://github.com/xudayarx299x/WNTDC-Windows-NT-Diagnostic-Console) diagnostics engine, used under the [MIT License](LICENSE). The license file applies to that code and to WNDP 6 (`src/`, `installer/`).
