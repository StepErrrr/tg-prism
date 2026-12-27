# TG Prism · Windows 11

[Русский](README.ru.md) · [Downloads](https://github.com/StepErrrr/tg-prism/releases) · [Build and validation](docs/BUILD.md)

An unofficial desktop companion using the Telegram API. Independent of Telegram. Early access with a Russian interface, Unicode messages and English/Russian manual translation. Live account delivery and microphone workflows still require verification.

<img src="docs/preview.png" width="398" alt="Two-second demo notification">

<img src="docs/expanded.png" width="390" alt="Recent chats in dark mode"> <img src="docs/light.png" width="390" alt="Light mode">

## Start

1. Use Windows 11 x64 build 22621+ with [Microsoft Visual C++ x64](https://aka.ms/vs/17/release/vc_redist.x64.exe). Verify the installer or portable ZIP with Get-FileHash against SHA256SUMS.txt. Binaries are unsigned. Follow Windows security warnings. .NET is bundled.
2. Run Setup for your own user or extract the entire ZIP. Start TGPrism.exe. Try **TGPrism.exe --demo** for separate synthetic data and a test notification in the tray. Demo never connects to Telegram.
3. For a real connection, register your own application at [my.telegram.org](https://my.telegram.org/apps). Enter API ID and hash only in Settings, then your phone, login code and 2FA if requested. Use an existing account. Reopen Settings from the tray if interrupted. Unusual login challenges may require an official client.
4. Hover at the top center or press **Ctrl+Alt+P**. Click a chat, review the target and press Enter to send. Shift+Enter adds a line. Escape collapses and keeps drafts in memory. Toggle the star or hide an individual chat in the editor. Ctrl+Alt+H masks content. A zero-opacity island can be restored via tray or hotkey. Turn off duplicate desktop alerts in your other client if needed.

<img src="docs/reply.png" width="398" alt="Quick reply using synthetic messages">

## Scope and privacy

* 58 × 3 DIP at 45%, 2 seconds after entrance, six display anchors. Tray pause, reconnect and quit. Low-frequency fullscreen check and best-effort Windows focus suppression. Use in-app DND for certainty. Display affinity cannot guarantee exclusion from screen sharing.
* Recent private and basic/supergroup chats, one latest item each. No channels, secret chats or expiring items. Search covers loaded previews. Explicit read button, optional quoted text reply and retry through TDLib for eligible failures. Telegram links depend on chat type. Voice uses the Windows mic after consent, M4A and installed playback codecs. RU/EN requests go to Telegram after confirmation.
* Manual vault stores text, paths and SHA-256 hashes, up to 100 items. No file copying. Reminders run in process. Shield flags some suspicious links offline and can miss threats. Counts summarize loaded unread items. No AI, training, telemetry or external model. See [Telegram terms](https://core.telegram.org/api/terms). Use the local summary, search and manual replies.
* Under %LOCALAPPDATA%/TGPrism, DPAPI protects SQLite values including API secrets and TDLib database key. TDLib manages the session. Cached avatars, audio and other media may be plaintext. Clear media in Settings. Sign out before uninstall to revoke the session and erase the vault. Uninstall offers to remove remaining data. Portable uses the same profile. Check updates manually in Settings for stable GitHub releases and verify downloaded installers by digest. Hashes do not prove authorship.
* Missing native library? Install the Microsoft runtime above. No preview? Check focus, mute, pause, DND, full screen and account status. Reconnect in the tray. If a hotkey is occupied, pick another letter in Settings.

See [limitations](docs/BUILD.md), [security](SECURITY.md) and [notices](THIRD-PARTY.md). MIT for original work.
