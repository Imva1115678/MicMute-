using System.IO;
using MicMute.Models;
using MicMute.Services;
using MicMute.ViewModels;
using MicMute.Views;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;
using System.Runtime.InteropServices;

internal static class Program
{
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    static void Pump() {
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(150) };
        timer.Tick+=(_,_)=> {timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
    static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++) {var child=VisualTreeHelper.GetChild(root,i);if(child is T match)yield return match;foreach(var nested in Find<T>(child))yield return nested;}
    }
    static void VerifyHiddenFeedback(MainViewModel vm,MainWindow window)
    {
        vm.Audio.Refresh();
        // Hardware tests explicitly choose a live device without rewriting the user's preference.
        if(!vm.Audio.Available)vm.Audio.Select(vm.Audio.Devices.FirstOrDefault()?.Id ?? "");
        if(!vm.Audio.Available)throw new Exception("Feedback test requires a microphone");
        bool original=vm.Audio.Muted; var saved=JsonSerializer.Serialize(vm.Settings);
        var overlay=new CompanionWindow(vm,false);int transitions=0;
        void Confirm(bool _) {transitions++;overlay.ShowStatus();}
        vm.Toggled+=Confirm;
        try {
            vm.Settings.SoundsEnabled=true;vm.Settings.Volume=.25;vm.Settings.CustomOnSound="";vm.Settings.CustomOffSound="";
            vm.Settings.DisableVisuals=false;vm.Settings.OverlayEnabled=true;vm.Settings.OverlayOn=true;vm.Settings.OverlayOff=true;
            window.Hide();
            using var binding=new HotkeyService(window,vm.Toggle);
            Check(binding.Register(true,0,0x77),"Hidden feedback test bind registered");
            for(int i=0;i<2;i++) {
                keybd_event(0x77,0,0,UIntPtr.Zero);keybd_event(0x77,0,2,UIntPtr.Zero);Pump();
                Check(transitions==i+1 && vm.Audio.Muted==(i==0?!original:original),"Hidden bind confirms real endpoint transition "+i);
                Check(vm.Sounds.Error=="" && vm.Sounds.LastPlayedKind==(vm.Audio.Muted?"off":"on") && vm.Sounds.IsPlaying,"Hidden bind starts matching sound "+i);
                Pump();Check(overlay.IsVisible && overlay.Opacity>.1,"Hidden bind displays MIC ON/OFF overlay "+i);
            }
        } finally {
            vm.Toggled-=Confirm;overlay.Close();
            if(vm.Audio.Available && vm.Audio.Muted!=original)vm.Audio.Toggle();
            var restore=JsonSerializer.Deserialize<AppSettings>(saved)!;
            foreach(var property in typeof(AppSettings).GetProperties())property.SetValue(vm.Settings,property.GetValue(restore));
        }
        Check(vm.Audio.Muted==original,"Hidden feedback test restores original mute");
    }
    static int count;
    static void Check(bool ok,string message) { if(!ok)throw new Exception(message); Console.WriteLine("PASS: "+message);count++; }
    [STAThread] static int Main(string[] args)
    {
        try {
            var serialized=JsonSerializer.Serialize(new AppSettings { Theme="Glass",WidgetEnabled=true,HotkeyKey=0x77 });
            var restored=JsonSerializer.Deserialize<AppSettings>(serialized)!;
            Check(restored.Theme=="Glass" && restored.WidgetEnabled && restored.HotkeyKey==0x77,"JSON settings roundtrip");
            using var audio=new AudioService(); audio.Refresh();
            Check(audio.Devices.Select(d=>d.Id).Distinct().Count()==audio.Devices.Count,"Capture endpoint IDs are unique");
            Console.WriteLine($"INFO: {audio.Devices.Count} capture endpoints, available={audio.Available}");
            audio.Select("MicMute-test-missing-endpoint");
            Check(!audio.Available && !audio.Toggle() && audio.Error.Length>0,"Unavailable endpoint cannot report successful mute");
            if(args.Contains("--hardware")) {
                audio.Select(audio.Devices.FirstOrDefault()?.Id ?? ""); if(!audio.Available) throw new Exception("Hardware test requires a microphone");
                bool original=audio.Muted;
                try { Check(audio.Toggle() && audio.Muted!=original,"Core Audio mute write/readback"); audio.Poll(); Check(audio.Muted!=original,"Core Audio state stays synchronized"); }
                finally { if(audio.Available && audio.Muted!=original) audio.Toggle(); }
                Check(audio.Muted==original,"Original microphone state restored");
            }
            var app=new System.Windows.Application();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/MicMute;component/Views/Styles.xaml")});
            using var vm=new MainViewModel();
            var window=new MainWindow(vm) { AllowClose=true };
            window.Show();
            bool ci=args.Contains("--ci");
            if(!ci) {
            int received=0;
            using(var hotkeys=new HotkeyService(window,()=>received++)) {
                Check(hotkeys.Register(true,6,0x77),"Register global Ctrl+Shift+F8");
                window.Hide();
                keybd_event(0x11,0,0,UIntPtr.Zero);keybd_event(0x10,0,0,UIntPtr.Zero);keybd_event(0x77,0,0,UIntPtr.Zero);
                keybd_event(0x77,0,2,UIntPtr.Zero);keybd_event(0x10,0,2,UIntPtr.Zero);keybd_event(0x11,0,2,UIntPtr.Zero);
                var frame=new System.Windows.Threading.DispatcherFrame();
                var wait=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(250)};
                wait.Tick+=(_,_)=> {wait.Stop();frame.Continue=false;};wait.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
                Check(received==1,"Global key dispatch while main window hidden");window.Show();
                Check(hotkeys.Register(true,0,0x77),"Single key binding enabled without reserving key");
                int delivered=0;window.PreviewKeyDown+=(_,e)=> { if(e.Key==System.Windows.Input.Key.F8)delivered++; };
                window.Activate();window.Focus();Pump();
                keybd_event(0x77,0,0,UIntPtr.Zero);Pump();keybd_event(0x77,0,0,UIntPtr.Zero);Pump();keybd_event(0x77,0,2,UIntPtr.Zero);Pump();
                Check(received==2 && delivered==2,"Bound key passes to focused window; hold toggles once");
                var typing=new TextBox();var editor=new Window { Content=typing,Width=320,Height=160,Title="MicMute input regression" };editor.Show();editor.Activate();typing.Focus();Pump();
                Check(hotkeys.Register(true,0,0x41),"Letter binding enabled");
                keybd_event(0x41,0,0,UIntPtr.Zero);keybd_event(0x41,0,2,UIntPtr.Zero);Pump();
                Check(received==3 && typing.Text.Length==1,"Bound letter types in another window and toggles");
                hotkeys.Suspended=true;keybd_event(0x41,0,0,UIntPtr.Zero);keybd_event(0x41,0,2,UIntPtr.Zero);Pump();
                Check(received==3 && typing.Text.Length==2,"Capture suspension does not block typing");hotkeys.Suspended=false;
                Check(hotkeys.Register(false,0,0),"Global hotkey disable");
                keybd_event(0x41,0,0,UIntPtr.Zero);keybd_event(0x41,0,2,UIntPtr.Zero);Pump();
                Check(received==3 && typing.Text.Length==3,"Disabled binding leaves typing intact");editor.Close();
            }
            using(var sounds=new SoundService()) {
                var soundSettings=new AppSettings { Volume=0 };
                foreach(string preset in new[]{"Soft","Click","Glass","Digital","Minimal"}) { sounds.Preview(preset,soundSettings);Check(sounds.Error=="","Preset decodes and plays: "+preset); }
                string imported=sounds.Import(Path.Combine(SettingsService.DataDirectory,"presets","Soft-on-v3.wav"));
                Check(File.Exists(imported),"Custom WAV import validates and copies"); File.Delete(imported);
                bool rejected=false;try {sounds.Import("test.exe");}catch(InvalidDataException){rejected=true;}Check(rejected,"Unsupported custom sound rejected");
                soundSettings.CustomOffSound=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
                sounds.Play("off",soundSettings);
                Check(sounds.LastPlayedKind=="off" && sounds.IsPlaying && sounds.Error.Contains("пресет"),"Missing custom off sound falls back to playing preset");
                sounds.Play("settings",soundSettings);
                Check(sounds.LastPlayedKind=="off","Settings effect cannot interrupt mute confirmation");
                soundSettings.SoundsEnabled=false;sounds.Play("off",soundSettings);
                Check(sounds.Error=="","Disabled sounds clear stale playback warning");
            }
            } else Console.WriteLine("SKIP: global input and audio playback require interactive desktop/output; run locally without --ci");
            foreach(string preset in new[]{"Soft","Click","Glass","Digital","Minimal"}) {
                foreach(string kind in new[]{"on","off","settings"}) {
                    using var wav=new NAudio.Wave.WaveFileReader(SoundService.PreparePreset(preset,kind));
                    var buffer=new byte[4096];Check(wav.TotalTime.TotalMilliseconds>=60 && wav.Read(buffer,0,buffer.Length)>0,"Offline preset WAV valid: "+preset+"/"+kind);
                }
            }
            foreach(string theme in ThemeService.Themes) {
                vm.Settings.Theme=theme; ThemeService.Apply(vm.Settings,window);
                for(int page=0;page<7;page++) {window.ShowPage(page);window.UpdateLayout();}
                Check(true,"All settings pages render: "+theme);
            }
            vm.Settings.Theme="Black"; vm.Settings.Animations=false;vm.Settings.Opacity=1;ThemeService.Apply(vm.Settings,window);window.ShowPage(0);window.UpdateMeter();window.UpdateLayout();Pump();
            var widget=new CompanionWindow(vm,true);widget.Configure();widget.Show();widget.Update();widget.Close();
            var overlay=new CompanionWindow(vm,false);overlay.Configure();overlay.ShowStatus();overlay.Close();
            Check(true,"Widget and overlay native windows instantiate");
            window.ShowPage(0);window.UpdateLayout();Pump();
            var deviceCombo=Find<ComboBox>(window).First();deviceCombo.IsDropDownOpen=true;Pump();
            Check(deviceCombo.Items.Count==vm.Audio.Devices.Count && deviceCombo.IsDropDownOpen,"Themed microphone picker opens with live devices");
            deviceCombo.IsDropDownOpen=false;
            vm.Settings.DisableVisuals=false;vm.Settings.OverlayEnabled=true;vm.Settings.VisualAnimations=false;
            var transient=new CompanionWindow(vm,false);transient.ShowPreview();Pump();Check(transient.IsVisible,"Overlay preview shows without changing microphone");
            if(vm.Audio.Muted)vm.Settings.OverlayOff=false;else vm.Settings.OverlayOn=false;
            transient.Update();Check(transient.IsVisible,"Preview survives normal-state suppression and refresh");
            vm.Settings.DisableVisuals=true;transient.Update();Check(!transient.IsVisible,"Global visual disable hides preview");vm.Settings.DisableVisuals=false;transient.Close();
            vm.Settings.OverlayOn=true;vm.Settings.OverlayOff=true;
            var filtered=new CompanionWindow(vm,false);filtered.ShowStatus();
            if(vm.Audio.Muted)vm.Settings.OverlayOff=false;else vm.Settings.OverlayOn=false;
            filtered.Update();Check(!filtered.IsVisible,"Disallowed microphone state hides existing overlay");filtered.Close();
            vm.Settings.OverlayOff=true;vm.Settings.OverlayOn=true;
            var hoverWidget=new CompanionWindow(vm,true);vm.Settings.WidgetHoverOnly=true;hoverWidget.Configure();hoverWidget.Show();
            var widgetPanel=(Border)hoverWidget.Content;
            widgetPanel.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0) { RoutedEvent=UIElement.MouseLeaveEvent });
            Check(widgetPanel.Opacity==.08,"Hover-only widget returns to low visibility");hoverWidget.Close();
            window.ShowPage(4);window.UpdateLayout();
            var slider=Find<Slider>(window).First();slider.ApplyTemplate();
            Check(slider.Template.FindName("PART_Track",slider) is System.Windows.Controls.Primitives.Track,"Themed slider creates functional track");
            vm.Settings.VisualAnimations=true;vm.Settings.Animations=true;vm.Settings.OverlaySeconds=1;
            var animatedOverlay=new CompanionWindow(vm,false);
            window.Hide();animatedOverlay.ShowStatus();Pump();Pump();
            Check(animatedOverlay.IsVisible && animatedOverlay.Opacity>.1,"Animated overlay visible while main window hidden");
            for(int i=0;i<10;i++)Pump();
            Check(!animatedOverlay.IsVisible,"Animated overlay hides after configured duration");
            animatedOverlay.ShowStatus();Pump();Pump();
            Check(animatedOverlay.IsVisible && animatedOverlay.Opacity>.1,"Overlay reappears after previous fade out in tray");
            animatedOverlay.Close();
            if(args.Contains("--hardware")) VerifyHiddenFeedback(vm,window);
            window.Show();vm.Settings.Animations=false;
            string output=Path.GetFullPath("artifacts");Directory.CreateDirectory(output);
            window.ShowPage(4);window.UpdateLayout();Pump();
            var visualBmp=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);visualBmp.Render(window);
            var visualEncoder=new PngBitmapEncoder();visualEncoder.Frames.Add(BitmapFrame.Create(visualBmp));using(var visualFile=File.Create(Path.Combine(output,"overlay-settings.png")))visualEncoder.Save(visualFile);
            window.ShowPage(0);window.UpdateLayout();Pump();
            var bmp=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(window);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var file=File.Create(Path.Combine(output,"main-window.png")))encoder.Save(file);
            window.ShutdownView();window.Close();app.Shutdown();
            Console.WriteLine($"{count} checks passed");return 0;
        } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
    }
}
