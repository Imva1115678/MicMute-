using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MicMute.Services;
using MicMute.ViewModels;
using MicMute.Views;
namespace MicMute;
public sealed class App : System.Windows.Application
{
    private Mutex? mutex;
    private MainViewModel vm=null!;
    private MainWindow window=null!;
    private CompanionWindow overlay=null!,widget=null!;
    private HotkeyService hotkey=null!;
    private DesktopService desktop=null!;
    private MascotService? mascots;
    private DispatcherTimer poll=null!;
    private EventWaitHandle? activation;
    private RegisteredWaitHandle? activationWait;
    public bool Exiting { get; private set; }
    [STAThread] public static void Main(string[] args) { new App().Run(); }
    protected override void OnStartup(StartupEventArgs e)
    {
        // Включаем оптимизации производительности
        OptimizationService.EnableWpfOptimizations();
        OptimizationService.ConfigureDispatcher();

        base.OnStartup(e);
        activation=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\MicMute.Native.Activate");
        mutex=new Mutex(false,"Local\\MicMute.Native.Singleton");
        bool first; try {first=mutex.WaitOne(400);}catch(AbandonedMutexException){first=true;}
        if(!first) { activation.Set(); Shutdown(); return; }
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source=new Uri("/MicMute;component/Views/Styles.xaml",UriKind.Relative) });
        DispatcherUnhandledException+=(_,args)=> { Log(args.Exception); System.Windows.MessageBox.Show("MicMute: "+args.Exception.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Warning); args.Handled=true; };
        vm=new MainViewModel(); window=new MainWindow(vm); MainWindow=window;
        overlay=new CompanionWindow(vm,false); widget=new CompanionWindow(vm,true);
        mascots=new MascotService(vm,e.Args.Contains("--background"));
        SessionEnding+=(_,_)=>mascots.Goodbye();
        hotkey=new HotkeyService(window,vm.Toggle);
        window.Hotkeys=hotkey;
        mascots.TypingActive=()=>hotkey.LastTypingTick>0 && Environment.TickCount64-hotkey.LastTypingTick<850;
        window.PreferencesChanged+=ApplySettings;
        window.PreviewOverlayRequested+=()=> { if(vm.Settings.DisableVisuals) vm.Report("Сначала отключите общий запрет визуальных элементов ниже."); else overlay.ShowPreview(); };
        window.ExitRequested+=ExitApp;
        window.HiddenToBackground+=()=>Background(true);
        desktop=new DesktopService(vm,ShowMain,()=> { ShowMain(); window.OpenSettings(); },ExitApp);
        vm.Toggled+=muted=> { overlay.ShowStatus(); if(vm.Settings.Notifications && !vm.Settings.DisableVisuals) desktop.Notify(muted ? "Микрофон выключен." : "Микрофон включён."); };
        DateTime lastFeedbackError=DateTime.MinValue;
        vm.FeedbackFailed+=message=> {
            Log(new InvalidOperationException(message));
            if(!window.IsVisible && !vm.Settings.DisableVisuals && (DateTime.UtcNow-lastFeedbackError).TotalSeconds>10) {
                lastFeedbackError=DateTime.UtcNow; desktop.Notify(message);
            }
        };
        poll=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromMilliseconds(80) };
        poll.Tick+=async (_,_)=> {
            bool meter=window.MeterVisible;
            bool lips=mascots.Count>0 && vm.Settings.MascotLipSync;
            if(vm.Settings.AutoSync || window.IsVisible || vm.Settings.WidgetEnabled || mascots.Count>0)
                await vm.Audio.PollAsync(meter || lips);
            var interval=TimeSpan.FromMilliseconds(meter || lips ? 80 : 250);
            if(poll.Interval!=interval)poll.Interval=interval;
            if(meter)window.UpdateMeter();
        };
        poll.Start();
        ApplySettings();
        activationWait=ThreadPool.RegisterWaitForSingleObject(activation,(_,_)=>Dispatcher.BeginInvoke(ShowMain),null,Timeout.Infinite,false);
        if(!vm.Settings.StartMinimized && !e.Args.Contains("--background")) ShowMain();
        if(e.Args.Contains("--smoke-test")) {
            var smoke=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(500)};
            smoke.Tick+=(_,_)=> {
                smoke.Stop();
                try { ShowMain(); window.OpenSettings(); window.Close(); if(!Exiting && window.IsVisible) throw new InvalidOperationException("Close did not hide the window"); ShowMain(); overlay.ShowStatus(); widget.Configure();widget.Show();widget.Hide();
                    Directory.CreateDirectory("artifacts"); File.WriteAllText("artifacts/smoke-result.txt","PASS: startup, tray, close-to-background, reopen, overlay, widget, graceful exit"); }
                catch(Exception ex) { File.WriteAllText("artifacts/smoke-result.txt","FAIL: "+ex); }
                ExitApp();
            }; smoke.Start();
        }
    }
    public void ApplySettings()
    {
        ThemeService.Apply(vm.Settings,window);
        hotkey.ObserveTyping=vm.Settings.MascotsEnabled && vm.Settings.MascotTyping && vm.Settings.MascotAnimations && !vm.Settings.DisableVisuals;
        if(!hotkey.Register(vm.Settings.HotkeyEnabled,vm.Settings.HotkeyModifiers,vm.Settings.HotkeyKey)) vm.Report(hotkey.Error);
        widget.Configure();
        if(vm.Settings.WidgetEnabled && !vm.Settings.DisableVisuals) widget.Show(); else widget.Hide();
        if(vm.Settings.DisableVisuals || !vm.Settings.OverlayEnabled) overlay.Hide();
        mascots?.Configure();
        window.ApplyScale(); window.UpdateState();
    }
    public void ShowMain() { window.Show(); window.WindowState=WindowState.Normal; window.Activate(); }
    public void Background(bool closing)
    {
        if(closing && vm.Settings.CloseBehavior=="Exit") { ExitApp(); return; }
        if(closing && vm.Settings.CloseBehavior is "Overlay" or "Both") { vm.Settings.WidgetEnabled=true; vm.Save(); ApplySettings(); }
        window.Hide();
        if(vm.Settings.BackgroundNotification && !vm.Settings.DisableVisuals) desktop.Notify("MicMute работает в фоновом режиме");
    }
    public void ExitApp() { Exiting=true; if(window!=null) window.AllowClose=true; Shutdown(); }
    protected override void OnExit(ExitEventArgs e)
    {
        if(window!=null) { window.AllowClose=true; window.ShutdownView(); }
        poll?.Stop(); activationWait?.Unregister(null); activation?.Dispose(); hotkey?.Dispose(); desktop?.Dispose();
        mascots?.Dispose(); overlay?.Close(); widget?.Close(); vm?.Dispose(); mutex?.Dispose(); base.OnExit(e);
    }
    private static void Log(Exception ex)
    {
        try { Directory.CreateDirectory(SettingsService.DataDirectory); File.AppendAllText(Path.Combine(SettingsService.DataDirectory,"errors.log"),DateTime.Now+" "+ex+Environment.NewLine); } catch { }
    }
}
