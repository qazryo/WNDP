# WNDP 5.5 GUI v1

**WNDP (Windows NT Diagnostic Panel)** is a Windows diagnostics toolkit with a compiled WPF desktop panel and a PowerShell 7 command-line console.

## Ownership

Bu projenin kaynak kodu ve fikri Xudayar'a aittir. | The source code and concept for this project belong to Xudayar.

## Download and install

Run [`WNDP_Setup.exe`](WNDP_Setup.exe) and choose **GUI + CLI**, **GUI**, or **CLI**. The installer creates Desktop and Start Menu shortcuts. The standalone panel executable is also included as `WNDP.exe`.

## Requirements

- Windows with .NET Framework WPF support.
- PowerShell 7 (`pwsh.exe`) to run diagnostic actions and the CLI.
- Administrator privileges for diagnostics that inspect or change protected system settings.

The GUI remains responsive while diagnostic actions run in a background PowerShell process. The interface and installer support Turkish and English.

## Command line

The installer creates the CLI shortcut. To launch it directly:

```powershell
pwsh -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\WNDP_CLI_v5_5.ps1
```

Some diagnostic actions can change system settings or perform cleanup. Review each action and its prompts before confirming.

## Source files

- `WNDP_GUI.cs` and `WNDP_Main.xaml` — compiled WPF interface.
- `WNDP_Installer.cs` — self-contained installer and shortcut creation.
- `WNDP_Backend.ps1` — diagnostic action engine used by the GUI.
- `WNDP_CLI_v5_5.ps1` — telemetry console and command-line tools.
- `WNDP.png` and `WNDP.ico` — panel logo and application icon.
