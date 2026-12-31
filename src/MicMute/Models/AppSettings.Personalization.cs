using System.Collections.Generic;
namespace MicMute.Models;
public sealed partial class AppSettings
{
    public string CustomBackground { get; set; } = "#141820";
    public string CustomPanel { get; set; } = "#242C38";
    public string CustomText { get; set; } = "#F4F5F6";
    public double OnVolume { get; set; } = 1;
    public double OffVolume { get; set; } = 1;
    public string OnPreset { get; set; } = "";
    public string OffPreset { get; set; } = "";
    public bool MascotsEnabled { get; set; }
    public bool MascotPhrases { get; set; } = true;
    public string MascotPhraseMode { get; set; } = "Добрые";
    public bool MascotAnimations { get; set; } = true;
    public bool MascotWalking { get; set; } = true;
    public bool MascotFollowCursor { get; set; } = true;
    public bool MascotLipSync { get; set; } = true;
    public bool MascotTyping { get; set; } = true;
    public bool MascotBedtime { get; set; } = true;
    public bool MascotFriendship { get; set; } = true;
    public bool MascotSounds { get; set; }
    public double MascotVolume { get; set; } = .25;
    public bool MascotSpeechWarning { get; set; }
    public List<MascotSettings> Mascots { get; set; } = new() { new() { Kind="Микрофон" } };
}
public sealed class MascotSettings
{
    public string Kind { get; set; } = "Микрофон";
    public double X { get; set; } = double.MinValue;
    public double Y { get; set; } = double.MinValue;
}
