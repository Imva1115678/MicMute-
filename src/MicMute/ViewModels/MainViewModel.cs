using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MicMute.Models;
using MicMute.Services;
namespace MicMute.ViewModels;
public sealed class RelayCommand(Action action) : ICommand
{
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => action();
    public event EventHandler? CanExecuteChanged { add {} remove {} }
}
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    public AppSettings Settings { get; private set; }
    public AudioService Audio { get; } = new();
    public SoundService Sounds { get; } = new();
    private readonly SettingsService storage = new();
    public ICommand ToggleCommand { get; }
    public string Status => !Audio.Available ? "МИКРОФОН НЕДОСТУПЕН" : Audio.Muted ? "Микрофон выключен" : "Микрофон включён";
    public string StatusEnglish => !Audio.Available ? "NO MIC" : Audio.Muted ? "MIC OFF" : "MIC ON";
    public string StatusDetail => !Audio.Available ? "Подключите выбранное устройство" : Audio.Muted ? "Звук с выбранного устройства заблокирован" : "Выбранный микрофон передаёт звук";
    public string Error { get; private set; } = "";
    public event Action? Changed;
    public event Action<bool>? Toggled;
    public event Action<string>? FeedbackFailed;
    public MainViewModel()
    {
        Settings = storage.Load(); Error = storage.Error;
        ToggleCommand = new RelayCommand(Toggle);
        Audio.StateChanged += AudioChanged; Audio.Refresh(Settings.DeviceId);
        if(string.IsNullOrEmpty(Settings.DeviceId)) Settings.DeviceId = Audio.SelectedId;
    }
    private void AudioChanged() { Notify(nameof(Status)); Notify(nameof(StatusDetail)); Notify(nameof(StatusEnglish)); Changed?.Invoke(); }
    public void Toggle()
    {
        if (Audio.Toggle()) {
            // Visual confirmation is independent of output-device or custom-sound failures.
            Toggled?.Invoke(Audio.Muted);
            Sounds.Play(Audio.Muted ? "off" : "on",Settings);
            if (!string.IsNullOrEmpty(Sounds.Error)) FeedbackFailed?.Invoke(Sounds.Error);
        } else FeedbackFailed?.Invoke(Audio.Error);
        Changed?.Invoke();
    }
    public void Select(string id) { Settings.DeviceId=id; Audio.Select(id); Save(); }
    public void Save()
    {
        try { storage.Save(Settings); Error=""; } catch(Exception ex) { Error="Настройки не сохранены: " + ex.Message; }
        Changed?.Invoke();
    }
    public void Report(string error) { Error=error; Changed?.Invoke(); }
    public void Reset() { Settings=new(); Audio.Select(""); Audio.Refresh(""); Settings.DeviceId=Audio.SelectedId; Save(); }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify([CallerMemberName] string? name=null) => PropertyChanged?.Invoke(this,new(name));
    public void Dispose() { Audio.Dispose(); Sounds.Dispose(); }
}
