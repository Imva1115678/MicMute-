using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
namespace MicMute.Services;

/// <summary>Observes key presses without reserving or swallowing them in other applications.</summary>
public sealed class HotkeyService : IDisposable
{
    private delegate IntPtr KeyboardProc(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] private static extern IntPtr SetWindowsHookEx(int id,KeyboardProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? module);
    private readonly Dispatcher dispatcher;
    private readonly Action callback;
    private readonly KeyboardProc procedure;
    private IntPtr hook;
    private uint currentModifiers,currentKey;
    private bool enabled,held,disposed;
    // Only a timestamp leaves the hook: no text, key history or files.
    public long LastTypingTick { get; private set; }
    public bool ObserveTyping { get; set; }
    public bool Suspended { get; set; }
    public string Error { get; private set; }="";
    public HotkeyService(Window window,Action callback)
    {
        dispatcher=window.Dispatcher;this.callback=callback;procedure=Observe;
    }
    public bool Register(bool enabled,uint modifiers,uint key)
    {
        Error="";
        if(disposed) { Error="Служба горячих клавиш завершена.";return false; }
        if(!enabled && !ObserveTyping) { this.enabled=false;held=false;if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);hook=IntPtr.Zero;return true; }
        if(enabled && (key<8 || key>254 || (modifiers&~15u)!=0)) { Error="Выберите обычную клавишу или комбинацию.";return false; }
        if(hook==IntPtr.Zero) {
            hook=SetWindowsHookEx(13,procedure,GetModuleHandle(null),0);
            if(hook==IntPtr.Zero) { Error="Не удалось включить бинд: "+new Win32Exception(Marshal.GetLastWin32Error()).Message;return false; }
        }
        if(currentKey!=key || currentModifiers!=modifiers) held=false;
        this.enabled=enabled;currentKey=key;currentModifiers=modifiers;return true;
    }
    private static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
    private IntPtr Observe(int code,IntPtr message,IntPtr data)
    {
        // Never run audio/IO inside the hook: Windows imposes a strict callback timeout.
        if(code>=0 && !disposed) {
            uint key=(uint)Marshal.ReadInt32(data);int msg=message.ToInt32();
            if(ObserveTyping && msg is 0x100 or 0x104 && (key is >=0x30 and <=0x5A or >=0x60 and <=0x6F or >=0xBA and <=0xE2 or 0x20 or 0x08 or 0x0D) && !Down(0x11) && !Down(0x12) && !Down(0x5B) && !Down(0x5C))
                LastTypingTick=Environment.TickCount64;
            if(enabled && key==currentKey) {
                if(msg is 0x101 or 0x105) held=false;
                else if(msg is 0x100 or 0x104) {
                    bool first=!held;held=true;
                    uint mods=(Down(0x12)?1u:0)|(Down(0x11)?2u:0)|(Down(0x10)?4u:0)|((Down(0x5B)||Down(0x5C))?8u:0);
                    if(first && !Suspended && mods==currentModifiers)
                        dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=> { if(!disposed && this.enabled && !Suspended) callback(); }));
                }
            }
        }
        return CallNextHookEx(hook,code,message,data);
    }
    public void Dispose() { disposed=true;enabled=false;if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);hook=IntPtr.Zero;GC.KeepAlive(procedure); }
}
