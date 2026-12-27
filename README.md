<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/banner-dark.svg">
    <source media="(prefers-color-scheme: light)" srcset="docs/brand/banner-light.svg">
    <img alt="Helix: your NAS drives, connected and kept that way" src="docs/brand/banner-light.svg" width="100%">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/HilthonTT/Helix/actions/workflows/ci.yml"><img alt="CI" src="https://img.shields.io/github/actions/workflow/status/HilthonTT/Helix/ci.yml?branch=main&label=CI&style=flat&labelColor=151A21"></a>
  <a href="https://github.com/HilthonTT/Helix/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://img.shields.io/github/actions/workflow/status/HilthonTT/Helix/codeql.yml?branch=main&label=CodeQL&style=flat&labelColor=151A21"></a>
  <a href="https://github.com/HilthonTT/Helix/releases"><img alt="Release" src="https://img.shields.io/github/v/release/HilthonTT/Helix?label=release&color=2F6BE8&style=flat&labelColor=151A21"></a>
  <img alt="Platforms" src="https://img.shields.io/badge/platform-Windows%20%C2%B7%20macOS-2F6BE8?style=flat&labelColor=151A21">
  <img alt=".NET 11" src="https://img.shields.io/badge/.NET-11-2F6BE8?style=flat&labelColor=151A21">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-2F6BE8?style=flat&labelColor=151A21"></a>
</p>

<p align="center">
  <a href="https://hilthontt.github.io/Helix/"><b>Documentation</b></a> ·
  <a href="https://github.com/HilthonTT/Helix/releases/latest"><b>Download</b></a> ·
  <a href="https://hilthontt.github.io/Helix/docs/quick-start/"><b>Quick start</b></a>
</p>

<p align="center">
  <img src="website/public/media/overview.gif" alt="Signing in to Helix, then visiting the drives, files, audit log and settings" width="900" />
</p>

## What it does

Helix maps SMB, WebDAV and NFS shares to drive letters (or folders on macOS), watches them,
and brings them back when they drop — after sleep, on a new network, or when the NAS wakes
up. When a drive will not connect, a four-step check tells you why.

It works with any SMB, WebDAV or NFS server: Synology, QNAP, TrueNAS, Unraid, a Raspberry Pi
running Samba, or a plain Windows share.

- **Connect** one drive, a ticked selection, a saved group or everything, from the window,
  the tray, a global shortcut, a schedule or the command line.
- **Reconnect** unattended: a watchdog, Wake-on-LAN for a sleeping NAS, a home-network pin
  and an away address for VPN access.
- **Diagnose** the name, the server, the share and credentials, and the letter, step by step.
- **Keep it safe**: a SQLCipher-encrypted database, PBKDF2 passwords, a recovery key and
  AES-256-GCM vault exports.
- **See trends**: storage use over time for each volume, and which drives keep dropping,
  on the Insights page.
- **Make it yours**: eight themes (Dark by default) and six languages.
- **Work from the terminal**: `helix-tui` shows and controls the same drives from the keyboard (Windows, built from source).

<div align="center">
  <img src="website/public/media/diagnose.gif" alt="Running the connection check on a drive whose server does not answer" width="900" />
</div>

<div align="center">
  <img src="website/public/media/tui.gif" alt="Signing in to helix-tui, checking a drive and opening the groups" width="900" />
</div>

## Install

Download the latest [release](https://github.com/HilthonTT/Helix/releases/latest):

- **Windows 10+** — `Helix-<tag>-win-x64.zip` (or `win-arm64`). Unzip anywhere and run
  `Helix.App.exe`; the build is self-contained.
- **macOS 15+** — `Helix-<tag>-macos.zip`, drag `Helix.app` to Applications. The bundle is
  unsigned, so right-click → **Open** the first time. Releases 2.4.0 to 2.5.0 had no macOS
  build; 2.5.1 brings it back.

See [Installation](https://hilthontt.github.io/Helix/docs/installation/) for details.

## Build from source

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download) and the MAUI workload
(Visual Studio 2026 on Windows, Xcode on macOS).

```bash
git clone https://github.com/HilthonTT/Helix.git
cd Helix
dotnet build Helix.slnx
dotnet test Helix.slnx
```

`scripts/` wraps building, testing, publishing and migrations in PowerShell. The
[Development](https://hilthontt.github.io/Helix/docs/development/) and
[Architecture](https://hilthontt.github.io/Helix/docs/architecture/) pages cover the rest,
and [CONTRIBUTING.md](CONTRIBUTING.md) the pull request checklist.

## Community

Questions, ideas and setups are welcome in
[Discussions](https://github.com/HilthonTT/Helix/discussions); bugs go in
[Issues](https://github.com/HilthonTT/Helix/issues). If Helix keeps your drives connected,
a ⭐ helps other people find it.

## License

[MIT](LICENSE). Security issues: please follow [SECURITY.md](SECURITY.md) rather than opening
a public issue.
