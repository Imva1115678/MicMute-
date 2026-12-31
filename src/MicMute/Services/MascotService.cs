using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using MicMute.ViewModels;
using MicMute.Views;
namespace MicMute.Services;
public sealed class MascotService : IDisposable
{
    private readonly MainViewModel vm;
    private readonly List<MascotWindow> windows=new();
    private readonly BackgroundSounds sounds=new();
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background) {Interval=TimeSpan.FromMilliseconds(33)};
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly MascotDialogue dialogue=new(Random.Shared);
    private double previous;
    private bool? lastMute;
    private DateTime lastPlay=DateTime.UtcNow,playingUntil;
    public int Count=>windows.Count;
    private readonly bool startup;
    public Func<bool>? TypingActive { get; set; }
    private DateTime lastDesktopCheck=DateTime.UtcNow,lastBedtime=DateTime.MinValue;
    private int previousWindows=-1;
    public MascotService(MainViewModel vm,bool startup=false) {this.vm=vm;this.startup=startup;vm.Audio.StateChanged+=Update;timer.Tick+=Tick;}
    private delegate bool EnumWindowProc(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowProc callback,IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
    private static int CountDesktopWindows() {
        int count=0;
        EnumWindows((hwnd,_)=>{GetWindowThreadProcessId(hwnd,out uint process);if(process!=(uint)Environment.ProcessId&&IsWindowVisible(hwnd)&&GetWindowTextLength(hwnd)>0)count++;return true;},IntPtr.Zero);
        return count;
    }
    public void Configure()
    {
        vm.Settings.Mascots.RemoveAll(p=>p.Kind is not ("Микрофон" or "Claude"));
        if(!vm.Settings.MascotsEnabled||vm.Settings.DisableVisuals){Clear();return;}
        if(windows.Count!=Math.Min(3,vm.Settings.Mascots.Count) || windows.Where((w,i)=>!ReferenceEquals(w.Pet,vm.Settings.Mascots[i])).Any()) {
            Clear();int index=0;foreach(var p in vm.Settings.Mascots.Take(3)) {
                var w=new MascotWindow(vm,p,index++,dialogue);windows.Add(w);
                w.Clicked+=()=>PlayVoice();w.Show();
                w.Say(MascotBehavior.Welcome(DateTime.Now.Hour,startup,TimeSpan.FromMilliseconds(Environment.TickCount64)));w.Wave();
            }
        }
        for(int i=0;i<windows.Count;i++)windows[i].Configure(i);
        if(windows.Count==0){timer.Stop();return;}
        timer.Interval=TimeSpan.FromMilliseconds(vm.Settings.MascotAnimations?33:100);
        if(!timer.IsEnabled)previous=clock.Elapsed.TotalSeconds;
        timer.Start();Update();
    }
    private void PlayVoice() {if(vm.Settings.MascotSounds)sounds.Mascot(vm.Audio.Muted,vm.Settings.MascotVolume);}
    private void Update()
    {
        bool changed=lastMute.HasValue&&lastMute.Value!=vm.Audio.Muted;lastMute=vm.Audio.Muted;
        foreach(var w in windows){if(changed)w.React(vm.Audio.Muted,preservePhrase:true);else w.UpdateState();}
        if(changed&&windows.Count>0)PlayVoice();
    }
    [StructLayout(LayoutKind.Sequential)] private struct CursorPoint {public int X,Y;}
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out CursorPoint point);
    private void Tick(object? sender,EventArgs e)
    {
        double now=clock.Elapsed.TotalSeconds,elapsed=Math.Clamp(now-previous,0,.1);previous=now;
        Point? cursor=vm.Settings.MascotFollowCursor&&GetCursorPos(out var p)?new Point(p.X,p.Y):null;
        bool typing=vm.Settings.MascotTyping && (TypingActive?.Invoke()??false);
        bool playing=DateTime.UtcNow<playingUntil,fast=false;
        foreach(var w in windows) {
            w.Tick(elapsed,playing,cursor,typing);
            fast|=w.NeedsFastTick;
        }
        var interval=TimeSpan.FromMilliseconds(fast?33:100);
        if(timer.Interval!=interval)timer.Interval=interval;
        if(vm.Settings.MascotAnimations&&vm.Settings.MascotFriendship&&windows.Count>1&&(DateTime.UtcNow-lastPlay).TotalSeconds>65) {
            lastPlay=DateTime.UtcNow;playingUntil=DateTime.UtcNow.AddSeconds(2);
            int leader=Random.Shared.Next(windows.Count);
            for(int i=0;i<windows.Count;i++) {
                var pet=windows[(leader+i)%windows.Count];
                if(!pet.PhraseVisible)pet.Say(i switch {0=>"Кто со мной прыгать?",1=>"Я! Раз, два, три!",_=>"И я с вами!"});
                pet.Jump();
            }
        }
        if(vm.Settings.MascotBedtime && MascotBehavior.IsNight(DateTime.Now.Hour) && (DateTime.UtcNow-lastDesktopCheck).TotalSeconds>=10) {
            var check=DateTime.UtcNow;int count=CountDesktopWindows();
            if(MascotBehavior.MayBeBedtime(DateTime.Now.Hour,previousWindows,count,check-lastDesktopCheck) && (check-lastBedtime).TotalHours>=4) {
                lastBedtime=check;foreach(var w in windows)w.Say("Если собираешься отдыхать — спокойной ночи! 🌙");
            }
            previousWindows=count;lastDesktopCheck=check;
        } else if(!vm.Settings.MascotBedtime || !MascotBehavior.IsNight(DateTime.Now.Hour)) {previousWindows=-1;lastDesktopCheck=DateTime.UtcNow;}
    }
    public void Goodbye(){foreach(var w in windows)w.Say(DateTime.Now.Hour>=21||DateTime.Now.Hour<6?"Спокойной ночи!":"До встречи! Береги себя.");}
    private void Clear(){timer.Stop();foreach(var w in windows)w.Close();windows.Clear();lastMute=null;}
    public void Dispose(){vm.Audio.StateChanged-=Update;Clear();sounds.Dispose();}
}
