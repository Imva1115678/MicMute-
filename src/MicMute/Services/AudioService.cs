using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

namespace MicMute.Services;
public sealed record AudioDevice(string Id, string Name);
public sealed class AudioService : IDisposable
{
    // Empty preference means the normal Windows input, independent of the communications role.
    public string PreferredId { get; private set; } = "";
    public string SelectedId { get; private set; } = "";
    public string SelectedName { get; private set; } = "";
    public IReadOnlyList<AudioDevice> Devices { get; private set; } = Array.Empty<AudioDevice>();
    public bool Available { get; private set; }
    public bool Muted { get; private set; }
    public float Peak { get; private set; }
    public string Error { get; private set; } = "";
    public event Action? StateChanged;

    private readonly MMDeviceEnumerator enumerator=new();
    private readonly Monitor monitor=new();
    private readonly Func<string,int,Sample> toggleDevice;
    public AudioService() { toggleDevice=monitor.Toggle; }
    internal AudioService(Func<string,int,Sample> toggleDevice) { this.toggleDevice=toggleDevice; }
    private int revision;
    private readonly System.Threading.SemaphoreSlim audioGate=new(1,1);
    private bool disposed;
    private long retryAt;

    private static MMDevice Resolve(MMDeviceEnumerator source,string id) =>
        id.Length==0 ? source.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia) : source.GetDevice(id);

    private static void Validate(MMDevice device)
    {
        if(device.DataFlow!=DataFlow.Capture || device.State!=DeviceState.Active)
            throw new InvalidOperationException("Выбранный микрофон отключён или недоступен.");
    }

    private static List<AudioDevice> ListInputs(MMDeviceEnumerator source)
    {
        var devices=new List<AudioDevice>();
        foreach(var device in source.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active)) {
            using(device)devices.Add(new AudioDevice(device.ID,device.FriendlyName));
        }
        return devices;
    }

    private bool listing;
    public async Task RefreshListAsync()
    {
        if(disposed || listing)return;
        listing=true;
        try {
            var list=await Task.Run(()=>{
                using var source=new MMDeviceEnumerator();
                return ListInputs(source);
            });
            if(disposed || Devices.SequenceEqual(list))return;
            Devices=list;
            StateChanged?.Invoke();
        } finally { listing=false; }
    }

    public void Refresh(string? preferredId=null)
    {
        PreferredId=preferredId??PreferredId;
        try {
            var list=ListInputs(enumerator);
            if(!Devices.SequenceEqual(list))Devices=list;
        } catch(Exception ex) { revision++;Fail(ex);return; }
        Select(PreferredId);
    }

    public void Select(string id)
    {
        PreferredId=id;
        revision++;
        try {
            using var device=Resolve(enumerator,id);
            Validate(device);
            Apply(new(device.ID,device.FriendlyName,device.AudioEndpointVolume.Mute,0),true);
        } catch(Exception ex) { Fail(ex); }
    }

    // Each press gets a real read/write/readback. Meter ticks never queue behind toggles.
    public async Task<bool> ToggleAsync()
    {
        int version=revision;
        string preference=PreferredId;
        await audioGate.WaitAsync();
        try {
            if(disposed || revision!=version)return false;
            Sample result;
            try { result=await Task.Run(()=>toggleDevice(preference,version)); }
            catch(Exception ex) {
                monitor.Dispose();
                if(!disposed && revision==version)Fail(ex);
                return false;
            }
            if(disposed || revision!=version)return false;
            Apply(result,true);
            return true;
        } finally { ReleaseGate(); }
    }

    private void ReleaseGate()
    {
        if(disposed)monitor.Dispose();
        audioGate.Release();
    }

    internal readonly record struct Sample(string Id,string Name,bool Muted,float Peak);

    // Exclusively used by one background read at a time. Never share COM handles with the UI.
    private sealed class Monitor : IDisposable
    {
        private MMDeviceEnumerator? source;
        private MMDevice? device;
        private long nextCheck;
        private int version=-1;
        private string id="",name="";

        private MMDevice Current(string preferred,int revision,bool force)
        {
            source??=new MMDeviceEnumerator();
            if(force || device==null || version!=revision || Environment.TickCount64>=nextCheck) {
                if(device==null || version!=revision || preferred.Length==0) {
                    var current=Resolve(source,preferred);
                    if(device!=null && version==revision && current.ID==id)
                        current.Dispose();
                    else {
                        device?.Dispose();
                        device=current;
                        id=device.ID;
                        name=device.FriendlyName;
                    }
                }
                Validate(device);
                version=revision;
                nextCheck=Environment.TickCount64+750;
            }
            return device;
        }

        public Sample Toggle(string preferred,int revision)
        {
            var volume=Current(preferred,revision,true).AudioEndpointVolume;
            bool requested=!volume.Mute;
            volume.Mute=requested;
            bool actual=volume.Mute;
            if(actual!=requested)throw new InvalidOperationException("Windows не подтвердила изменение состояния микрофона.");
            return new(id,name,actual,0);
        }

        public Sample Read(string preferred,int revision,bool measure)
        {
            var device=Current(preferred,revision,false);
            bool muted=device.AudioEndpointVolume.Mute;
            return new(id,name,muted,measure && !muted ? device.AudioMeterInformation.MasterPeakValue : 0);
        }

        public void Dispose()
        {
            device?.Dispose();device=null;
            source?.Dispose();source=null;
        }
    }

    public async Task PollAsync(bool measureLevel=true)
    {
        if(disposed || Environment.TickCount64<retryAt || !audioGate.Wait(0))return;
        var version=revision;
        var preference=PreferredId;
        try {
            Sample result;
            try { result=await Task.Run(()=>monitor.Read(preference,version,measureLevel)); }
            catch(Exception ex) {
                monitor.Dispose();
                if(!disposed && revision==version)Fail(ex);
                return;
            }
            if(!disposed && revision==version)Apply(result,false);
        } finally { ReleaseGate(); }
    }

    private void Apply(Sample sample,bool force,string error="")
    {
        bool changed=force || !Available || SelectedId!=sample.Id || SelectedName!=sample.Name || Muted!=sample.Muted || Error!=error;
        SelectedId=sample.Id;SelectedName=sample.Name;
        Available=true;Muted=sample.Muted;Peak=sample.Peak;Error=error;retryAt=0;
        if(changed)StateChanged?.Invoke();
    }

    private void Fail(Exception ex)
    {
        var message=(PreferredId.Length==0 ? "Микрофон Windows. " : "Выбранный микрофон. ")+ex.Message;
        bool changed=Available || Error!=message || SelectedId!=PreferredId;
        Available=false;Peak=0;SelectedId=PreferredId;SelectedName="";Error=message;
        retryAt=Environment.TickCount64+1200;
        if(changed)StateChanged?.Invoke();
    }

    public void Dispose()
    {
        disposed=true;
        if(audioGate.Wait(0))ReleaseGate();
        enumerator.Dispose();
    }
}
