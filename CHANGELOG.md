# Changelog

All notable changes to LEHA Guard are documented in this file.

## [1.0.4] — 01/01/2027

- Fixed ComboBox and ComboBoxItem control templates so selected values, hovered items, and dropdown text remain high-contrast and readable.
- Added standalone single-file `LEHA-Guard.exe` release asset in GitHub Actions so users can run a single executable without extracting a folder.

## [1.0.3] — 01/01/2027

- Fixed webcam lock contention between the motion watcher and keyboard/mouse intrusion capture so the front camera is released immediately and captures the person at the desk.
- Added multi-backend webcam initialization (`MSMF`, `DSHOW`, `ANY`) plus 4-frame sensor warm-up for reliable front-camera capture on Windows 10 and Windows 11 laptops.
- Removed automatic desktop screenshot fallback so evidence strictly records from the front camera.
- Included clean `GlobalUsings.cs` with `CaptureMode` alias to compile cleanly with zero errors.

## [1.0.2] — 01/01/2027

- Fixed dark-on-dark text contrast for CheckBox, TextBox, PasswordBox, and ComboBox controls across Dark and Light themes.
- Streamlined default mode to **Windows Desktop Guard**: keeps the normal Windows desktop active without a fake-lock overlay, prevents sleep indefinitely (or turns off display after a configurable number of seconds), and automatically captures webcam photos, video, or both when unauthorized input is detected.
- Added Capture Mode selector (Photo & Video, Photo Only, Video Only) and Auto Display-Off timer (in seconds) in Settings.

## [1.0.1] — 01/01/2027

- Added live bilingual English • Vietnamese (`EN • VI`) language switcher across dashboard, first-run consent, and system tray.
- Redesigned the system tray right-click popup with a custom Obsidian & Champagne-Gold renderer (`LuxuryTrayRenderer`), hairline borders, and gold hover indicator.
- Fixed `PrivacyConsentDialog` vertical sizing and checkbox text wrapping so the consent line never clips.
- Fixed WPF and WinForms global using ambiguities and TimeSpan format escape sequences.

## [1.0.0] — 31/12/2026

- Initial production release of LEHA Guard (versionCode 100) for Windows 10 and Windows 11 x64.
- One-button workstation protection with Guard Mode, Awake Mode, and Dark Mode.
- Native Windows Power Requests (`PowerCreateRequest` and `PowerSetRequest`) to keep AI, automation, rendering, and network workloads active without invoking native Windows lock (`Win+L`).
- Full-screen, topmost, multi-monitor overlay with four themes: Obsidian Black, Minimal Clock, Custom Image, and Glass Dark.
- PBKDF2-SHA256 salted PIN hashing and optional Windows Hello verification via native `CredUI`.
- Silent intrusion capture pipeline: 3-photo webcam burst, auto-extending MP4 video recording, optional microphone audio (disabled by default), and desktop screenshot fallback.
- Intrusion triggers for mouse activity, keyboard input, incorrect PIN attempts, region-masked webcam motion, USB device arrival or removal, and AC power or laptop lid state changes.
- Local SQLite persistence supporting both Standard AppData and Portable (`portable.txt`) modes, with retention limits, storage cap, settings export or import, and CSV evidence export.
- Remote alert channels for Telegram Bot API and generic HTTPS webhooks with built-in test delivery.
- Dual-channel in-app updater (GitHub Releases primary, self-hosted `update.json` fallback) with SHA-256 verification before installation.
