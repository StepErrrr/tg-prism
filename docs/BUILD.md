# Architecture and build

Windows x64, PowerShell 7.4+, .NET SDK 10.0.405, Visual C++ 2019+ x64. In a clean checkout run ./packaging/build.ps1. Output goes to artifacts. The script verifies a pinned NuGet Inno Setup compiler archive or accepts -Compiler with a local ISCC.exe path. Use dotnet format whitespace --verify-no-changes and dotnet run --project Tests. Tag v0.2.0-alpha.1 for a prerelease. Update version constants and tag guard together for subsequent builds.

WPF AllowsTransparency provides a per-pixel hit surface with no separate input host for the 3 DIP strip. WinUI window backdrops alone do not define its hit mask. User32 handles no-activate, display affinity and position. DWM transient acrylic backs the custom settings and utility windows. The optional island composition accent is undocumented and may have no effect. WPF draws the translucent gradient fallback. Core owns the island view model, typed preferences and DPAPI SQLite store. Telegram marshals the TDLib JSON interface on a worker and dispatches immutable snapshots. App composes services and WPF views on the dispatcher. No embedded API credentials.

References: [WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/windows/), [backdrops](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/system-backdrop-controller), [TDLib](https://core.telegram.org/tdlib/getting-started), [translation](https://core.telegram.org/api/translation), [GitHub assets](https://docs.github.com/en/rest/releases/releases).

## Verification and gaps

Automated synthetic checks exercise state, timers, filtering, masking, bounded vault, message construction, DPAPI, SQLite, native version and rejection of invalid parameters. On Windows 11 build 26300, i5-12400F, 12 logical processors, Release --demo --qa, 10 seconds after synthetic reply, process CPU delta divided by elapsed time and processor count was 0.495%, final working set 178 MiB. No authenticated session. Demo render captures are 2x WPF visual exports. Run QA in a disposable current directory to write PNGs and qa.txt.

Still needed: manual phone/2FA, send and retry against a test account, offline recovery, mic and remote playback, exclusive games, DPI and monitor matrix, sleep and screen sharing, sustained frame timing. No full history, channel feed, automated AI or semantic search. Optional TG Wrapped counts days, sent messages and received notification events from opt-in to year end. No word extraction. Search and unread counts cover the bounded recent snapshot. Media budget is a TDLib optimization target, not a hard disk quota. Tray recovery and explicit DND are fallback controls. No ARM64 or signing.



## Registration

Only the publisher registers a Telegram app at https://my.telegram.org/apps. For a local developer launch, supply TELEGRAM_API_ID and TELEGRAM_API_HASH in the process environment before first start. The profile stores a DPAPI-protected copy. Never put secrets in project files, CLI arguments, logs or chat.

For a configured distribution use a trusted isolated Windows build machine, inject those same environment variables from a protected secret store and run ./packaging/build.ps1 -IncludeRegistration. Use an ephemeral workspace and discard build intermediates after packaging. This switch embeds a registration resource that can be extracted from the binaries. Distribute only if the owner accepts that exposure. Public CI deliberately omits the switch and receives no Telegram credentials. Existing profiles take precedence. Sign out via Telegram account before switching accounts.

В открытом релизе нет ключей приложения Telegram. Издатель регистрирует своё приложение на my.telegram.org/apps и передаёт TELEGRAM_API_ID и TELEGRAM_API_HASH в окружение процесса при первом запуске или закрытой сборке. При сборке с -IncludeRegistration данные можно извлечь из файла. Не публикуйте эту сборку без согласия владельца регистрации. Пользователю настроенной сборки достаточно отсканировать код или войти по номеру.

The QR view encodes only the latest TDLib authorizationStateWaitOtherDeviceConfirmation link in memory. TDLib rotates the link. No QR enters a log, screenshot or persistent settings. The demo QA exercises the encoder with synthetic input and the adapter tests cover updates. No live token was issued in tests.

## Windows QA for 0.2.0

One 1920 × 1080 display at 100%, WPF tier 2. DWM accepted transient backdrop, a rendered surface pixel had alpha 196/255. No screen pixels outside the app were sampled. This does not measure optical blur radius. The foreground test window could not activate. The independent window-bounds test hid and restored the overlay. Debounce and exit handlers passed using simulated hover state. No claims about exclusive games, real QR login, authentication persistence across devices, or frame rate.
