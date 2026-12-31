using System;
using System.Diagnostics;
using System.Drawing;
using Microsoft.Win32;
using MicMute.ViewModels;
using Forms=System.Windows.Forms;
namespace MicMute.Services;
public sealed class DesktopService : IDisposable
{
    private readonly Forms.NotifyIcon tray;
    private readonly MainViewModel vm;
    private readonly Forms.ToolStripMenuItem toggle;
    private readonly Icon on,off;
    public DesktopService(MainViewModel vm,Action show,Action settings,Action exit)
    {
        this.vm=vm;
        using var stream=System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/MicMute;component/Assets/MicMute.ico"))!.Stream;
        on=new Icon(stream);
        off=CreateOffIcon();
        var menu=new Forms.ContextMenuStrip(); toggle=new Forms.ToolStripMenuItem("Переключить микрофон",null,(_,_)=>vm.Toggle()); menu.Items.Add(toggle);
        menu.Items.Add("Открыть MicMute",null,(_,_)=>show()); menu.Items.Add("Настройки",null,(_,_)=>settings()); menu.Items.Add(new Forms.ToolStripSeparator()); menu.Items.Add("Завершить",null,(_,_)=>exit());
        tray=new Forms.NotifyIcon { Icon=on,Text="MicMute",ContextMenuStrip=menu,Visible=true };
        tray.DoubleClick+=(_,_)=>show(); vm.Changed+=Update; Update();
    }
    private static Icon CreateOffIcon()
    {
        using var stream=System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/MicMute;component/Assets/MicMuteOff.ico"))!.Stream;
        return new Icon(stream);
    }
    private void Update()
    {
        var text="MicMute — "+vm.Status;
        if(tray.Text==text)return;
        tray.Text=text;
        tray.Icon=vm.Audio.Muted && vm.Audio.Available ? off : on;
        toggle.Enabled=vm.Audio.Available; toggle.Text=vm.Audio.Muted ? "Включить микрофон" : "Выключить микрофон";
    }
    public void Notify(string text) { tray.ShowBalloonTip(2200,"MicMute",text,Forms.ToolTipIcon.None); }
    public static void SetStartup(bool enabled)
    {
        using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if(enabled) key.SetValue("MicMute","\""+Environment.ProcessPath+"\" --background"); else key.DeleteValue("MicMute",false);
    }
    public void Dispose() { vm.Changed-=Update; tray.Visible=false; tray.Dispose(); on.Dispose(); off.Dispose(); }
}
