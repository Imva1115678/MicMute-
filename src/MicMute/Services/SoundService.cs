using System;
using System.IO;
using NAudio.Wave;
using NAudio.Vorbis;
using MicMute.Models;

namespace MicMute.Services;
public sealed class SoundService : IDisposable
{
    private WaveOutEvent? output;
    private WaveStream? reader;
    public string Error { get; private set; } = "";
    public string LastPlayedKind { get; private set; } = "";
    public bool IsPlaying => output?.PlaybackState == PlaybackState.Playing;
    private DateTime stateSoundUntil;
    public void Play(string kind, AppSettings settings)
    {
        if (!settings.SoundsEnabled) { Error=""; return; }
        bool state = kind is "on" or "off";
        // Navigation/settings clicks must not cut off a microphone confirmation.
        if (!state && DateTime.UtcNow < stateSoundUntil) return;
        string custom = kind == "on" ? settings.CustomOnSound : kind == "off" ? settings.CustomOffSound : "";
        float volume = ResolveVolume(kind,settings);
        string preset = kind == "on" && !string.IsNullOrEmpty(settings.OnPreset) ? settings.OnPreset : kind == "off" && !string.IsNullOrEmpty(settings.OffPreset) ? settings.OffPreset : settings.SoundPreset;
        try {
            if (!string.IsNullOrEmpty(custom)) {
                try { PlayFile(custom, volume); }
                catch (Exception ex) {
                    PlayFile(Generate(preset, kind), volume);
                    Error = "Пользовательский звук недоступен; воспроизведён пресет. " + ex.Message;
                }
            } else PlayFile(Generate(preset, kind), volume);
            LastPlayedKind = kind;
            if (state) stateSoundUntil = DateTime.UtcNow + (reader?.TotalTime ?? TimeSpan.FromMilliseconds(300));
        } catch (Exception ex) { Error = "Звук не воспроизведён. Проверьте устройство вывода Windows: " + ex.Message; }
    }
    public static float ResolveVolume(string kind, AppSettings s) => (float)Math.Clamp(s.Volume * (kind == "on" ? s.OnVolume : kind == "off" ? s.OffVolume : s.EffectsVolume),0,1);
    public void PlayMascot(bool muted, double volume)
    {
        try { PlayFile(PrepareMascotSound(muted),(float)Math.Clamp(volume,0,1)); } catch(Exception ex) { Error=ex.Message; }
    }
    public static string PrepareMascotSound(bool muted)
    {
        string dir=Path.Combine(SettingsService.DataDirectory,"presets");Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,muted?"pet-muffled-v1.wav":"pet-happy-v1.wav");
        if(File.Exists(path))return path;
        const int rate=22050;double duration=muted?.32:.36;
        using var writer=new WaveFileWriter(path,new WaveFormat(rate,16,1));
        for(int i=0;i<(int)(rate*duration);i++) {
            double t=i/(double)rate,p=t/duration;
            double envelope=Math.Sin(Math.PI*p)*Math.Sin(Math.PI*p);
            double f=muted?155+12*Math.Sin(t*40):390+120*p;
            double trill=.65+.35*Math.Sin(2*Math.PI*(muted?11:7)*t);
            double tone=Math.Sin(2*Math.PI*f*t)+(muted?.08:.18)*Math.Sin(4*Math.PI*f*t);
            writer.WriteSample((float)(tone*envelope*trill*.22));
        }
        return path;
    }
    public void Preview(string preset, AppSettings settings)
    {
        try { PlayFile(Generate(preset, "on"), (float)settings.Volume); }
        catch (Exception ex) { Error = ex.Message; }
    }
    public void PreviewFile(string path, AppSettings settings)
    {
        try { PlayFile(path, (float)settings.Volume); } catch (Exception ex) { Error = ex.Message; }
    }
    private static WaveStream Open(string path) => Path.GetExtension(path).Equals(".ogg", StringComparison.OrdinalIgnoreCase) ? new VorbisWaveReader(path) : new AudioFileReader(path);
    private void PlayFile(string path, float volume)
    {
        Dispose(); Error = "";
        reader = Open(path); output = new WaveOutEvent { Volume = Math.Clamp(volume, 0, 1) };
        output.Init(reader); output.Play();
    }
    public string Import(string source)
    {
        var ext = Path.GetExtension(source).ToLowerInvariant();
        if (ext is not (".wav" or ".mp3" or ".ogg")) throw new InvalidDataException("Поддерживаются WAV, MP3 и OGG.");
        if (new FileInfo(source).Length > 20 * 1024 * 1024) throw new InvalidDataException("Максимальный размер звука — 20 МБ.");
        using (var test = Open(source)) {
            if (test.TotalTime.TotalSeconds > 30) throw new InvalidDataException("Выберите короткий звук до 30 секунд.");
            var buffer = new byte[4096]; if (test.Read(buffer, 0, buffer.Length) == 0) throw new InvalidDataException("Звуковой файл пуст.");
        }
        string dir = Path.Combine(SettingsService.DataDirectory, "sounds"); Directory.CreateDirectory(dir);
        string destination = Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
        File.Copy(source, destination); return destination;
    }
    public static string PreparePreset(string preset, string kind)
    {
        if(preset is not ("Soft" or "Click" or "Glass" or "Digital" or "Minimal") || kind is not ("on" or "off" or "settings" or "success" or "click"))
            throw new ArgumentException("Неизвестный пресет или тип звука.");
        return Generate(preset,kind);
    }
    private static string Generate(string preset, string kind)
    {
        string dir = Path.Combine(SettingsService.DataDirectory, "presets"); Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, preset + "-" + kind + "-v3.wav"); if (File.Exists(path)) return path;
        // Stable musical intervals rather than a sweeping alarm-like chirp.
        bool state = kind is "on" or "off", off = kind == "off";
        double frequency = preset switch { "Click" => 740, "Glass" => 1046.5, "Digital" => 523.25, "Minimal" => 330, _ => 440 };
        double duration = state ? (preset == "Glass" ? .32 : .24) : .065;
        int count = (int)(44100 * duration);
        using var writer = new WaveFileWriter(path, new WaveFormat(44100, 16, 1));
        for (int i = 0; i < count; i++) {
            double t=i/44100.0;
            double Note(double start,double f,double length) {
                double local=t-start;if(local<0 || local>=length)return 0;
                double p=local/length;
                double envelope=Math.Min(1,local/.008)*Math.Pow(1-p,1.6);
                double phase=2*Math.PI*f*local;
                double tone=Math.Sin(phase);
                if(preset=="Glass")tone+=.18*Math.Sin(phase*2)+.06*Math.Sin(phase*3);
                if(preset=="Digital")tone+=.12*Math.Sin(phase*3);
                if(preset=="Click")tone*=Math.Exp(-3*p);
                return tone*envelope;
            }
            double sample=state ? Note(0,frequency*(off?1.5:1),duration*.7)+Note(.075,frequency*(off?1:1.5),duration-.075) : Note(0,frequency*(kind=="settings"?1.25:kind=="success"?1.5:1),duration);
            writer.WriteSample((float)(sample*(preset=="Minimal"?.16:.42)));
        }
        return path;
    }
    public void Dispose() { output?.Stop(); output?.Dispose(); output = null; reader?.Dispose(); reader = null; }
}

// Only the newest pending sound matters. The mute operations themselves are never merged.
public sealed class BackgroundSounds : IDisposable
{
    private readonly SoundService player=new();
    private Action<SoundService>? next;
    private bool running,disposed;
    public string Error { get; private set; }="";
    public string LastPlayedKind=>player.LastPlayedKind;
    public bool IsPlaying=>running || player.IsPlaying;
    public event Action<string>? ErrorChanged;

    public void Confirm(bool muted,AppSettings settings)
    {
        var snapshot=settings.SoundSnapshot();
        Enqueue(sound=>sound.Play(muted?"off":"on",snapshot));
    }

    public void Mascot(bool muted,double volume)=>Enqueue(sound=>sound.PlayMascot(muted,volume));

    // Queue bookkeeping runs on the WPF dispatcher. Decoding and WaveOut never run there.
    private async void Enqueue(Action<SoundService> play)
    {
        if(disposed)return;
        next=play;
        if(running)return;
        running=true;
        try {
            while(!disposed && next is { } current) {
                next=null;
                await System.Threading.Tasks.Task.Run(()=>current(player));
                if(!disposed && next==null && Error!=player.Error) {
                    Error=player.Error;
                    ErrorChanged?.Invoke(Error);
                }
            }
        } finally {
            running=false;
            if(disposed)player.Dispose();
        }
    }

    public void Dispose()
    {
        disposed=true;
        next=null;
        if(!running)player.Dispose();
    }
}
