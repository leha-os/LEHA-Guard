# Privacy & Security Model

LEHA Guard is designed strictly for authorized workstation owners protecting their own Windows machines.

## Local-First Guarantees

- **Zero Telemetry**: LEHA Guard contains no analytics, no advertising, no crash-upload beacons, and no third-party tracking SDKs.
- **Local Storage**: All SQLite databases, logs, photos, video clips, and fallback screenshots remain on your machine under `%AppData%\LEHA Guard` and `Pictures\LEHA-Guard` (or beside the executable in Portable Mode when `portable.txt` is present).
- **Hashed PIN Storage**: Protection PINs are never stored in plain text. Every PIN is hashed with a unique 128-bit cryptographic salt using PBKDF2-SHA256 (120,000 iterations) and verified in constant time.
- **Hardware & OS Respect**: LEHA Guard does not attempt to bypass Windows camera LEDs, OS camera privacy toggles, or microphone permissions. Microphone recording is disabled by default.
- **Explicit First-Run Consent**: On initial launch, the workstation owner must review and confirm the local capture privacy notice before the application initializes protection features.
- **Optional Remote Alerts**: Outbound network traffic occurs only when you explicitly enable Telegram Bot alerts, HTTPS webhook alerts, or update checks.
