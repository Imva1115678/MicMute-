# MicMute

Native WPF / .NET 10, Windows x64. One process, explicit application lifetime, single instance. MVVM state is shared by main window, tray and companion windows.

## Module contracts
- `Models/AppSettings.cs`: JSON-persisted preferences. SettingsService uses atomic replace in LocalAppData/MicMute.
- `Services/AudioService.cs`: NAudio Core Audio capture endpoints; selected endpoint mute is read back after writes. PollAsync reads mute and peak on a worker with separate COM objects and discards stale results. FollowWindowsDefault resolves the Multimedia capture role in the background and before every toggle. Manual selection stays pinned. ToggleAsync serializes writes and their readbacks on the same gate as the monitor. Meter ticks skip a busy gate. BackgroundSounds retains only the newest pending confirmation. Never represent a failed write as success.
- `Services/HotkeyService.cs`: WH_KEYBOARD_LL observer always calls CallNextHookEx; does not reserve or suppress keys. Key-down latch prevents auto-repeat; audio work is dispatched outside the hook. Shared combinations with other applications are allowed.
- `Services/SoundService.cs`: NAudio playback, Vorbis decoding, generated short WAV presets, custom imports copied to app data.
- `Services/ThemeService.cs`: dynamic WPF resources and DWM acrylic backdrop.
- `Services/DesktopService.cs`: tray, startup, notifications.
- `ViewModels/MainViewModel.cs`: shared state and commands.
- `Views/MainWindow.cs`, `Views/CompanionWindow.cs`: native WPF views; transient overlay is non-activating and click-through; widget accepts input only in its own bounds.

## Personalization update
- `AppSettings.Personalization.cs`: custom palette, independent state sound volume/preset, persisted pet collection (max 3).
- `MascotService`: one shared timer while pets are present (100 ms at rest, 33 ms during movement and reactions); subscribes to confirmed Core Audio state, independent sound output, disposes pet windows on disable/exit.
- `MascotWindow`: non-activating small native window, horizontal anchored walking, per-monitor work-area clamp, local phrases and vector art. No capture/recognition or AI network service.
- PopupBrush is independent from translucent Glass PanelBrush: separate popup HWND has no inherited DWM blur.
- See `docs/PERSONALIZATION.md` and `PROJECT_STATUS.md` for behavior, limitations and verification status.

## Honest platform limits
Topmost desktop windows work in windowed/borderless games; exclusive fullscreen and anti-cheat can hide overlays. No injection or game hooks. Windows controls notification visuals and suppression in Do Not Disturb. Endpoint mute only affects apps using that selected capture endpoint. No silent microphone state changes on exit/startup. Unsigned builds may show SmartScreen warnings.
