# MicMute

Native WPF / .NET 10, Windows x64. One process, explicit application lifetime, single instance. MVVM state is shared by main window, tray and companion windows.

## Module contracts
- `Models/AppSettings.cs`: JSON-persisted preferences. SettingsService uses atomic replace in LocalAppData/MicMute.
- `Services/AudioService.cs`: NAudio Core Audio capture endpoints; selected endpoint mute is read back after writes. Poll checks system mute/peak and reconnects after removal. Never represent a failed write as success.
- `Services/HotkeyService.cs`: WH_KEYBOARD_LL observer always calls CallNextHookEx; does not reserve or suppress keys. Key-down latch prevents auto-repeat; audio work is dispatched outside the hook. Shared combinations with other applications are allowed.
- `Services/SoundService.cs`: NAudio playback, Vorbis decoding, generated short WAV presets, custom imports copied to app data.
- `Services/ThemeService.cs`: dynamic WPF resources and DWM acrylic backdrop.
- `Services/DesktopService.cs`: tray, startup, notifications.
- `ViewModels/MainViewModel.cs`: shared state and commands.
- `Views/MainWindow.cs`, `Views/CompanionWindow.cs`: native WPF views; transient overlay is non-activating and click-through; widget accepts input only in its own bounds.

## Honest platform limits
Topmost desktop windows work in windowed/borderless games; exclusive fullscreen and anti-cheat can hide overlays. No injection or game hooks. Windows controls notification visuals and suppression in Do Not Disturb. Endpoint mute only affects apps using that selected capture endpoint. No silent microphone state changes on exit/startup. Unsigned builds may show SmartScreen warnings.
