using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;

namespace MicMute.Services;
public sealed record AudioDevice(string Id, string Name);
public sealed class AudioService : IDisposable
{
    private readonly MMDeviceEnumerator enumerator = new();
    private MMDevice? endpoint;
    private DateTime lastRefresh;
    public IReadOnlyList<AudioDevice> Devices { get; private set; } = Array.Empty<AudioDevice>();
    public string SelectedId { get; private set; } = "";
    public bool Available { get; private set; }
    public bool Muted { get; private set; }
    public float Peak { get; private set; }
    public string Error { get; private set; } = "";
    public event Action? StateChanged;

    public void Refresh(string preferredId = "")
    {
        lastRefresh = DateTime.UtcNow;
        try {
            var list = new List<AudioDevice>();
            foreach (var d in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)) {
                using (d) list.Add(new AudioDevice(d.ID, d.FriendlyName));
            }
            Devices = list;
            string id = string.IsNullOrEmpty(preferredId) ? SelectedId : preferredId;
            if (string.IsNullOrEmpty(id)) {
                try { using var def = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); id = def.ID; }
                catch { id = list.FirstOrDefault()?.Id ?? ""; }
            }
            // Never silently switch to another microphone after unplugging the selected one.
            if (endpoint == null || id != SelectedId || !list.Any(x => x.Id == id)) Select(id);
            StateChanged?.Invoke();
        } catch (Exception ex) { Fail(ex); }
    }
    public void Select(string id)
    {
        endpoint?.Dispose(); endpoint = null; SelectedId = id; Available = false; Peak = 0;
        try {
            if (string.IsNullOrEmpty(id)) { Error = "Нет доступных микрофонов. Подключите устройство и обновите список."; StateChanged?.Invoke(); return; }
            endpoint = enumerator.GetDevice(id);
            if (endpoint.State != DeviceState.Active) throw new InvalidOperationException("Выбранный микрофон отключён или недоступен.");
            Muted = endpoint.AudioEndpointVolume.Mute; Available = true; Error = "";
        } catch (Exception ex) { Fail(ex); }
        StateChanged?.Invoke();
    }
    public bool Toggle()
    {
        // Retry the same endpoint on demand even when background polling is disabled.
        if (!Available || endpoint == null) Refresh(SelectedId);
        if (!Available || endpoint == null) { Error = "Выбранный микрофон недоступен."; StateChanged?.Invoke(); return false; }
        try {
            bool requested = !endpoint.AudioEndpointVolume.Mute;
            endpoint.AudioEndpointVolume.Mute = requested;
            bool actual = endpoint.AudioEndpointVolume.Mute;
            Muted = actual;
            if (actual != requested) { Error = "Windows не подтвердила изменение состояния микрофона."; StateChanged?.Invoke(); return false; }
            Error = ""; StateChanged?.Invoke(); return true;
        } catch (Exception ex) { Fail(ex); return false; }
    }
    public void Poll()
    {
        if ((DateTime.UtcNow - lastRefresh).TotalSeconds > 3) Refresh();
        if (endpoint == null || !Available) return;
        try {
            if (endpoint.State != DeviceState.Active) throw new InvalidOperationException("Микрофон отключён.");
            bool previous = Muted;
            Muted = endpoint.AudioEndpointVolume.Mute;
            Peak = endpoint.AudioMeterInformation.MasterPeakValue;
            if (previous != Muted) StateChanged?.Invoke();
        } catch (Exception ex) { Fail(ex); }
    }
    private void Fail(Exception ex)
    {
        Available = false; Peak = 0; Error = "Микрофон недоступен: " + ex.Message;
        endpoint?.Dispose(); endpoint = null; StateChanged?.Invoke();
    }
    public void Dispose() { endpoint?.Dispose(); enumerator.Dispose(); }
}
