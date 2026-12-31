using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MicMute.ViewModels;
using Forms=System.Windows.Forms;
namespace MicMute.Views;
public sealed class CompanionWindow : Window
{
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    private readonly MainViewModel vm;
    private readonly bool widget;
    private readonly Border panel;
    private readonly MicSymbol icon = new();
    private readonly TextBlock title=new() { FontSize=16,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,Foreground=Brushes.White };
    private readonly TextBlock subtitle=new() { FontSize=11,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,3,0,0) };
    private readonly DispatcherTimer hideTimer=new();
    private Point press;
    private bool dragging,previewing;
    private int animationVersion;
    private double startLeft,startTop;
    public CompanionWindow(MainViewModel vm,bool widget)
    {
        this.vm=vm; this.widget=widget;
        WindowStyle=WindowStyle.None; AllowsTransparency=true; Background=Brushes.Transparent;
        ShowInTaskbar=false; ShowActivated=false; ResizeMode=ResizeMode.NoResize; Topmost=true;
        var stack=new StackPanel { VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Orientation=widget ? Orientation.Vertical : Orientation.Horizontal };
        icon.Width=widget ? 32 : 30; icon.Height=widget ? 32 : 30; stack.Children.Add(icon);
        if(!widget) {
            icon.Margin=new Thickness(0,0,16,0);
            var labels=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            title.HorizontalAlignment=HorizontalAlignment.Left;subtitle.HorizontalAlignment=HorizontalAlignment.Left;
            labels.Children.Add(title);labels.Children.Add(subtitle);stack.Children.Add(labels);
        }
        panel=new Border { Background=new SolidColorBrush(Color.FromArgb(248,22,24,27)),CornerRadius=new CornerRadius(widget ? 22 : 18),Child=stack,BorderBrush=new SolidColorBrush(Color.FromArgb(65,255,255,255)),BorderThickness=new Thickness(1) };
        Content=panel;
        SourceInitialized+=(_,_)=> { var hwnd=new WindowInteropHelper(this).Handle; int style=GetWindowLong(hwnd,-20); SetWindowLong(hwnd,-20,style|0x08000000|0x80|(widget ? 0 : 0x20)); };
        hideTimer.Tick+=(_,_)=> { hideTimer.Stop(); previewing=false; Fade(false); };
        if(widget) {
            panel.MouseLeftButtonDown+=(_,e)=> { press=PointToScreen(e.GetPosition(this)); startLeft=Left; startTop=Top; dragging=false; panel.CaptureMouse(); e.Handled=true; };
            panel.MouseMove+=(_,e)=> {
                if(!panel.IsMouseCaptured) return;
                Point current=PointToScreen(e.GetPosition(this)); var scale=VisualTreeHelper.GetDpi(this);
                double dx=(current.X-press.X)/scale.DpiScaleX,dy=(current.Y-press.Y)/scale.DpiScaleY;
                if(Math.Abs(dx)+Math.Abs(dy)>5) dragging=true;
                if(dragging) { Left=startLeft+dx; Top=startTop+dy; }
            };
            panel.MouseLeftButtonUp+=(_,e)=> {
                if(!panel.IsMouseCaptured) return; panel.ReleaseMouseCapture();
                if(!dragging) { vm.Toggle(); Pulse(); }
                else if(vm.Settings.SaveWidgetPosition) { var pos=PointToScreen(new Point(0,0)); vm.Settings.WidgetX=pos.X; vm.Settings.WidgetY=pos.Y; var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)pos.X,(int)pos.Y)); vm.Settings.Monitor=Array.IndexOf(Forms.Screen.AllScreens,screen); vm.Save(); }
                e.Handled=true;
            };
            panel.MouseEnter+=(_,_)=> { if(vm.Settings.WidgetHoverOnly) panel.Opacity=1; };
            panel.MouseLeave+=(_,_)=> { if(vm.Settings.WidgetHoverOnly) panel.Opacity=.08; };
            var menu=new ContextMenu(); var open=new MenuItem { Header="Открыть MicMute" }; open.Click+=(_,_)=> ((App)System.Windows.Application.Current).ShowMain(); menu.Items.Add(open); panel.ContextMenu=menu;
        }
        vm.Changed+=Update; Closed+=(_,_)=> { vm.Changed-=Update; hideTimer.Stop(); };
        Update();
    }
    public void Configure()
    {
        var s=vm.Settings;
        Width=widget ? s.WidgetSize : 224*s.OverlaySize; Height=widget ? s.WidgetSize : 86*s.OverlaySize;
        ((FrameworkElement)panel.Child).LayoutTransform=new ScaleTransform(widget ? 1 : s.OverlaySize,widget ? 1 : s.OverlaySize);
        Topmost=!widget || s.WidgetTopmost; Opacity=s.VisualOpacity;
        var screens=Forms.Screen.AllScreens; var screen=screens[Math.Clamp(s.Monitor,0,screens.Length-1)];
        var hwnd=new WindowInteropHelper(this).EnsureHandle(); var area=screen.WorkingArea;
        // Move HWND in physical coordinates first, so WM_DPICHANGED selects the target monitor DPI.
        SetWindowPos(hwnd,IntPtr.Zero,area.Left+24,area.Top+24,0,0,0x15);
        var dpi=VisualTreeHelper.GetDpi(this); int width=(int)Math.Ceiling(Width*dpi.DpiScaleX),height=(int)Math.Ceiling(Height*dpi.DpiScaleY);
        int x,y;
        if(widget && s.SaveWidgetPosition && s.WidgetX!=double.MinValue && s.WidgetY!=double.MinValue) {
            x=(int)Math.Clamp(s.WidgetX,area.Left,Math.Max(area.Left,area.Right-width)); y=(int)Math.Clamp(s.WidgetY,area.Top,Math.Max(area.Top,area.Bottom-height));
        } else {
            x=s.OverlayPosition.Contains("Left") ? area.Left+24 : area.Right-width-24;
            y=s.OverlayPosition.Contains("Bottom") ? area.Bottom-height-24 : area.Top+24;
            if(widget)y=Math.Min(area.Bottom-height-24,y+160);
        }
        SetWindowPos(hwnd,IntPtr.Zero,x,y,width,height,0x14);
        panel.Opacity=widget && s.WidgetHoverOnly ? .08 : 1;
    }
    public void Update()
    {
        if(!widget && (vm.Settings.DisableVisuals || (!previewing && (!vm.Settings.OverlayEnabled || (vm.Audio.Muted ? !vm.Settings.OverlayOff : !vm.Settings.OverlayOn))))) { hideTimer.Stop();Hide(); }
        icon.Set(vm.Audio.Muted,vm.Audio.Available); title.Text=vm.StatusEnglish;
        subtitle.Text=!vm.Audio.Available ? "Недоступен" : vm.Audio.Muted ? "Выключен" : "Включён";
        subtitle.Foreground=vm.Audio.Muted ? new SolidColorBrush(Color.FromRgb(255,82,95)) : new SolidColorBrush(Color.FromRgb(69,217,154));
        panel.BorderBrush=!vm.Audio.Available ? new SolidColorBrush(Color.FromArgb(70,160,165,175)) : vm.Audio.Muted ? new SolidColorBrush(Color.FromArgb(135,255,82,95)) : new SolidColorBrush(Color.FromArgb(100,69,217,154));
        ToolTip=vm.Status + "\n" + (widget ? "Нажмите для переключения · перетащите для перемещения" : "");
    }
    public void ShowStatus()
    {
        previewing=false;
        var s=vm.Settings;
        if(widget || s.DisableVisuals || !s.OverlayEnabled || (vm.Audio.Muted ? !s.OverlayOff : !s.OverlayOn)) return;
        Present();
        hideTimer.Interval=TimeSpan.FromSeconds(s.OverlaySeconds); hideTimer.Start();
    }
    public void ShowPreview()
    {
        if(widget || vm.Settings.DisableVisuals) return;
        previewing=true;
        Present();
        hideTimer.Interval=TimeSpan.FromSeconds(vm.Settings.OverlaySeconds); hideTimer.Start();
    }
    private void Present()
    {
        hideTimer.Stop();
        if(IsVisible && !previewing) {
            // Keep the overlay in place and cancel any pending fade-out.
            animationVersion++;
            BeginAnimation(OpacityProperty,null);
            Opacity=vm.Settings.VisualOpacity;
            return;
        }
        Configure(); Update(); Show();
        // Reassert z-order without activation when the main window is in the tray.
        SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),0,0,0,0,0x13);
        Fade(true);
    }
    private void Pulse()
    {
        if(!vm.Settings.VisualAnimations) return;
        panel.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(160)) { FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut } });
    }
    private void Fade(bool show)
    {
        int version=++animationVersion;
        double from=Opacity;
        BeginAnimation(OpacityProperty,null);
        Opacity=vm.Settings.VisualOpacity;
        if(!vm.Settings.VisualAnimations || !vm.Settings.Animations) { if(!show) Hide(); return; }
        var animation=new DoubleAnimation(show ? 0 : from,show ? vm.Settings.VisualOpacity : 0,TimeSpan.FromMilliseconds(180));
        animation.Completed+=(_,_)=> {
            if(version!=animationVersion) return;
            BeginAnimation(OpacityProperty,null);
            if(!show) Hide();
        };
        BeginAnimation(OpacityProperty,animation);
    }
}
