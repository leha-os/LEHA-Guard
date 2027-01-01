# Changelog

All notable changes to LEHA Guard are documented in this file.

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
