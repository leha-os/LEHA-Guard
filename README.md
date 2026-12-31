<p align="center">
  <img src="docs/assets/hero-banner.svg" alt="LEHA Guard — Stay Awake. Stay Guarded." width="100%"/>
</p>

<h1 align="center">LEHA Guard</h1>
<p align="center"><strong>Stay Awake. Stay Guarded.</strong></p>
<p align="center">
  Keep Windows workstations fully active for long-running AI, automation, rendering, and download workloads while presenting a multi-monitor protection overlay with silent intrusion evidence.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-1.0.0-D4B886?style=for-the-badge&labelColor=0D0F12" alt="Version 1.0.0"/>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%E2%80%A2%2011%20x64-15181E?style=for-the-badge&labelColor=0D0F12" alt="Platform Windows 10 and 11 x64"/>
  <img src="https://img.shields.io/badge/license-Apache%202.0-2A303C?style=for-the-badge&labelColor=0D0F12" alt="Apache License 2.0"/>
  <img src="https://img.shields.io/badge/build-GitHub%20Actions-6FA888?style=for-the-badge&labelColor=0D0F12" alt="Build Status"/>
</p>

<p align="center">
  <a href="https://github.com/leha-os/LEHA-Guard/releases/latest"><strong>Download Installer (LEHA-Guard-Setup.exe)</strong></a>
  &nbsp;•&nbsp;
  <a href="https://github.com/leha-os/LEHA-Guard/releases/latest"><strong>Download Portable ZIP</strong></a>
  <br/>
  <a href="https://github.com/leha-os/LEHA-Guard/releases/latest">Latest Release</a>
  &nbsp;•&nbsp;
  <a href="CHANGELOG.md">Changelog</a>
  &nbsp;•&nbsp;
  <a href="https://github.com/leha-os/LEHA-Guard/issues">Report an Issue</a>
  &nbsp;•&nbsp;
  <a href="LICENSE">License</a>
</p>

---

## Table of Contents

- [Overview](#overview)
- [Core Features](#core-features)
- [Operating Modes](#operating-modes)
- [Screenshots](#screenshots)
- [Installation & Portable Use](#installation--portable-use)
- [First-Use Guide](#first-use-guide)
- [Evidence & Privacy Model](#evidence--privacy-model)
- [Settings, Backup & Migration](#settings-backup--migration)
- [Update Channels](#update-channels)
- [Architecture](#architecture)
- [Build from Source & Release Process](#build-from-source--release-process)
- [Security Notes & Signing Status](#security-notes--signing-status)
- [Support & License](#support--license)

---

## Overview

LEHA Guard solves a specific engineering need: keeping a Windows 10 or Windows 11 workstation continuously awake without triggering native Windows lock (`Win+L`), so browser automation, AI agents, renders, and background transfers never stall. At the same time, a full-screen multi-monitor overlay shields your desk and silently captures local evidence if anyone interacts with the machine.

<p align="center">
  <img src="docs/assets/feature-showcase.svg" alt="LEHA Guard Core Capabilities" width="100%"/>
</p>

## Core Features

- **One-Button Protection**: Activate from the primary dashboard button, configurable global hotkey (`Ctrl + Shift + L`), system tray menu, or optional idle auto-activation.
- **Native Keep-Awake Power Requests**: Uses Windows `PowerCreateRequest` and `PowerSetRequest` to prevent system sleep, display sleep, screensaver activation, and automatic lock while preserving active workloads.
- **Multi-Monitor Protection Overlay**: Full-screen, topmost, borderless shield across every connected display with Obsidian Black, Minimal Clock, Custom Image, and Glass Dark themes.
- **Secure Unlock**: PBKDF2-SHA256 salted PIN hashing (never plain text) with optional Windows Hello verification and post-unlock intrusion summary.
- **Silent Intrusion Evidence Pipeline**: Captures a 3-photo webcam burst, auto-extending MP4 video clip (30 seconds default, configurable maximum), optional microphone audio (disabled by default), and automatic desktop screenshot fallback if the camera is busy or absent.
- **Comprehensive Triggers**: Detects mouse movement beyond threshold, clicks, scrolling, keyboard input, incorrect PIN attempts, region-masked webcam motion, USB device arrival or removal, and AC power or laptop lid changes.
- **Remote Alerts**: Optional Telegram Bot API and generic HTTPS webhook delivery with event photo, timestamp, trigger details, and built-in test button.
- **Dark & Light Themes**: Restrained obsidian and champagne-gold dark palette paired with a matching warm alabaster light theme.

## Operating Modes

| Mode | Behavior | Ideal Scenario |
| --- | --- | --- |
| **Mode A • Guard Mode** | Full-screen overlay on all monitors, keep-awake power request, and armed intrusion capture. | Stepping away while AI agents, browsers, or renders run. |
| **Mode B • Awake Mode** | Keep-awake only with usable desktop, minimal tray indicator, and optional idle dimming. | Monitoring dashboards or active desk sessions without sleep. |
| **Mode C • Dark Mode** | Powers displays off while workloads stay active; any physical input wakes directly into Guard Mode. | Overnight workloads requiring dark screens and desk protection. |

## Screenshots

**Screenshots pending real capture.** This package was built in a headless Linux environment where Windows WPF rendering and physical webcam hardware are unavailable. No generated mockups are presented as screenshots. Follow the exact capture checklist in [docs/SCREENSHOT_CHECKLIST.md](docs/SCREENSHOT_CHECKLIST.md) on a Windows 10 or Windows 11 x64 machine and save numbered captures under `docs/screenshots/`.

## Installation & Portable Use

### Installer (Recommended)

1. Download `LEHA-Guard-Setup.exe` from the [Latest Release](https://github.com/leha-os/LEHA-Guard/releases/latest).
2. Run the installer. Your settings and local SQLite database are stored in `%AppData%\LEHA Guard` and preserved across upgrades.
3. Uninstall offers an explicit prompt before removing user data.

### Portable Mode

1. Download `LEHA-Guard-v1.0.0-Portable-x64.zip` and extract it to any folder or removable drive.
2. Ensure `portable.txt` remains beside `LEHA-Guard.exe`. All settings, database files, logs, and evidence are stored inside the adjacent `Data` folder.
3. Copy the entire folder to migrate your configuration and evidence to another machine.

## First-Use Guide

1. Launch **LEHA Guard** and review the first-run workstation owner privacy notice.
2. Open **Settings**, set a 4 to 12 character **Protection PIN**, and click **Set PIN**.
3. Optionally configure your webcam, motion sensitivity, evidence folder, and Telegram or HTTPS webhook alerts.
4. Return to **Overview** and press **ENABLE PROTECTION** (or press `Ctrl + Shift + L`). After the 5-second grace period, intrusion detection is armed.

## Evidence & Privacy Model

- Captures are saved under `Pictures\LEHA-Guard\YYYY-MM-DD\HH-mm-ss_*.jpg` and `*.mp4` by default (configurable in Settings).
- Automatic retention pruning enforces both maximum age in days and maximum storage cap in megabytes.
- Zero telemetry, zero analytics, and zero advertising. Read the full disclosure in [docs/PRIVACY.md](docs/PRIVACY.md).

## Settings, Backup & Migration

- All application settings live in a single organized **Settings** page.
- Use **Export Settings** and **Import Settings** to back up or transfer your configuration JSON.
- In **History**, filter events by trigger, inspect burst photos and in-app video playback, open the evidence folder, delete individual events, or export the full log to CSV.

## Update Channels

LEHA Guard checks for updates automatically 5 seconds after startup (at most once every 24 hours, toggleable in Settings) and supports manual checks:

1. **Primary Channel**: GitHub Releases API (`leha-os/LEHA-Guard`).
2. **Fallback Channel**: Self-hosted `update.json` manifest on your website or VPS.

Before launching any downloaded installer, LEHA Guard verifies its **SHA-256** digest and preserves all user data during installation.

## Architecture

LEHA Guard is built on **C# 12, .NET 8, and WPF** with targeted Win32 P/Invoke interop, `OpenCvSharp4`, `NAudio`, and `Microsoft.Data.Sqlite`. WPF delivers deterministic multi-monitor topmost overlays, low idle overhead, and direct HWND access for system hooks. Full architectural details are documented in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

<p align="center">
  <img src="docs/assets/architecture.svg" alt="LEHA Guard System Architecture" width="100%"/>
</p>

```text
LEHA-Guard/
├── LEHA.Guard.sln
├── version.json
├── update.json
├── RELEASE_ONE_CLICK.ps1
├── BUILD_AND_SIGN.ps1
├── BUMP_VERSION.ps1
├── .github/workflows/release.yml
├── installer/LEHA-Guard.iss
├── docs/
│   ├── ARCHITECTURE.md
│   ├── PRIVACY.md
│   ├── BRAND.md
│   ├── SCREENSHOT_CHECKLIST.md
│   └── assets/
├── src/
│   ├── LEHA.Guard.Core/
│   └── LEHA.Guard.App/
└── tests/
    └── LEHA.Guard.Tests/
```

## Build from Source & Release Process

### Prerequisites

- Windows 10 or Windows 11 x64
- .NET 8 SDK
- Inno Setup 6 (for `LEHA-Guard-Setup.exe`)
- Git and GitHub CLI (`gh`) for one-click publishing

### Local Build

```powershell
powershell -ExecutionPolicy Bypass -File .\BUILD_AND_SIGN.ps1
```

### Version Bump

```powershell
powershell -ExecutionPolicy Bypass -File .\BUMP_VERSION.ps1 -NewVersion 1.0.1 -NewVersionCode 101
```

### One-Command GitHub Release

```powershell
powershell -ExecutionPolicy Bypass -File .\RELEASE_ONE_CLICK.ps1
```

## Security Notes & Signing Status

- **Platform Limitation**: Windows reserves `Ctrl+Alt+Del` at the kernel level. No user-mode application can block it. LEHA Guard blocks `Alt+Tab`, Windows keys, `Alt+F4`, and `Ctrl+Esc` to the maximum extent permitted by Windows.
- **Code Signing**: When `SIGN_CERT_BASE64` and `SIGN_CERT_PASSWORD` secrets are configured in GitHub Actions, both `LEHA-Guard.exe` and `LEHA-Guard-Setup.exe` are Authenticode signed and verified with `signtool`. Without those secrets, release binaries are built unsigned and clearly reported as unsigned. Never commit certificates or private keys to the repository.

## Support & License

- Issues and feature requests: [GitHub Issues](https://github.com/leha-os/LEHA-Guard/issues)
- Brand identity guidelines: [docs/BRAND.md](docs/BRAND.md)
- License: [Apache License 2.0](LICENSE) — Copyright © 2026 Le Ha

#LEHAGuard #KeepAwake #Windows #WorkstationSecurity #Productivity
