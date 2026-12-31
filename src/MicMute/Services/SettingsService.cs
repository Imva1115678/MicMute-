using System;
using System.IO;
using System.Text.Json;
using MicMute.Models;

namespace MicMute.Services;
public sealed class SettingsService
{
    public static string DataDirectory => AppContext.GetData("MicMute.TestDirectory") as string ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MicMute");
    private static readonly JsonSerializerOptions SaveOptions=new() {WriteIndented=true};
    public string Error { get; private set; } = "";
    public AppSettings Load()
    {
        try {
            var path = Path.Combine(DataDirectory, "settings.json");
            var s = File.Exists(path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new() : new AppSettings();
            s.Opacity = Math.Clamp(s.Opacity, .5, 1); s.UiScale = Math.Clamp(s.UiScale, .8, 1.4);
            s.Volume = Math.Clamp(s.Volume, 0, 1); s.EffectsVolume = Math.Clamp(s.EffectsVolume, 0, 1);
            s.OverlaySeconds = Math.Clamp(s.OverlaySeconds, 1, 3); s.OverlaySize = Math.Clamp(s.OverlaySize, .75, 1.5);
            s.WidgetSize = Math.Clamp(s.WidgetSize, 56, 140); s.VisualOpacity = Math.Clamp(s.VisualOpacity, .2, 1);
            s.OnVolume=Math.Clamp(s.OnVolume,0,1);s.OffVolume=Math.Clamp(s.OffVolume,0,1);s.MascotVolume=Math.Clamp(s.MascotVolume,0,1);
            s.MascotPhraseMode="Добрые"; s.MascotSpeechWarning=false;
            s.Mascots ??= new(); s.Mascots.RemoveAll(p=>p is null || p.Kind is not ("Микрофон" or "Claude"));
            if(s.Mascots.Count>3)s.Mascots.RemoveRange(3,s.Mascots.Count-3);
            s.Accent=ThemeService.ValidColor(s.Accent,"#45D99A");
            s.CustomBackground=ThemeService.ValidColor(s.CustomBackground,"#141820");s.CustomPanel=ThemeService.ValidColor(s.CustomPanel,"#242C38");s.CustomText=ThemeService.ValidColor(s.CustomText,"#F4F5F6");
            return s;
        } catch (Exception ex) { Error = "Настройки не прочитаны: " + ex.Message; return new(); }
    }
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DataDirectory);
        string path = Path.Combine(DataDirectory, "settings.json"), temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, SaveOptions));
        File.Move(temp, path, true);
    }
}
