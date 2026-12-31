namespace MicMute.Models;

public sealed partial class AppSettings
{
    internal AppSettings SoundSnapshot() => (AppSettings)MemberwiseClone();
    public string Theme { get; set; } = "Black";
    public string Accent { get; set; } = "#45D99A";
    public double Opacity { get; set; } = 0.94;
    public double UiScale { get; set; } = 1;
    public bool Animations { get; set; } = true;
    public bool FollowWindowsDefault { get; set; } = true;
    public string DeviceId { get; set; } = "";
    public bool AutoSync { get; set; } = true;
    public bool HotkeyEnabled { get; set; } = true;
    public uint HotkeyModifiers { get; set; } = 6;
    public uint HotkeyKey { get; set; } = 0x4D;
    public bool SoundsEnabled { get; set; } = true;
    public string SoundPreset { get; set; } = "Soft";
    public double Volume { get; set; } = 0.5;
    public double EffectsVolume { get; set; } = 0.5;
    public string CustomOnSound { get; set; } = "";
    public string CustomOffSound { get; set; } = "";
    public bool Notifications { get; set; } = false;
    public bool BackgroundNotification { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public string CloseBehavior { get; set; } = "Tray";
    public bool OverlayEnabled { get; set; } = true;
    public bool WidgetEnabled { get; set; }
    public bool OverlayOn { get; set; } = true;
    public bool OverlayOff { get; set; } = true;
    public double OverlaySeconds { get; set; } = 2;
    public string OverlayPosition { get; set; } = "TopRight";
    public double OverlaySize { get; set; } = 1;
    public double WidgetSize { get; set; } = 84;
    public double VisualOpacity { get; set; } = 0.92;
    public int Monitor { get; set; }
    public bool WidgetTopmost { get; set; } = true;
    public bool WidgetHoverOnly { get; set; }
    public bool SaveWidgetPosition { get; set; } = true;
    public bool VisualAnimations { get; set; } = true;
    public bool DisableVisuals { get; set; }
    public double WidgetX { get; set; } = double.MinValue;
    public double WidgetY { get; set; } = double.MinValue;
}
