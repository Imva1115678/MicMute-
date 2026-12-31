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
    static T WaitFor<T>(Task<T> task) {
        while(!task.IsCompleted)Pump();
        return task.GetAwaiter().GetResult();
    }
    static void Pump() {
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(150) };
        timer.Tick+=(_,_)=> {timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
    static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++) {var child=VisualTreeHelper.GetChild(root,i);if(child is T match)yield return match;foreach(var nested in Find<T>(child))yield return nested;}
    }
    static void VerifyRapidToggle()
    {
        int count=0,inFlight=0,overlap=0;
        bool muted=false;
        using var audio=new AudioService((_,_)=>{
            if(Interlocked.Increment(ref inFlight)!=1)Interlocked.Increment(ref overlap);
            Thread.Sleep(6);
            muted=!muted;
            Interlocked.Decrement(ref inFlight);
            return new AudioService.Sample("test","Test",muted,0);
        });
        var states=new List<bool>();
        audio.StateChanged+=()=>states.Add(audio.Muted);
        var burst=Enumerable.Range(0,40).Select(_=>audio.ToggleAsync()).ToArray();
        var timer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(10)};
        timer.Tick+=(_,_)=>{if(!burst[^1].IsCompleted)count++;};
        timer.Start();
        var results=WaitFor(Task.WhenAll(burst));
        timer.Stop();
        Check(results.All(ok=>ok) && overlap==0 && states.SequenceEqual(Enumerable.Range(0,40).Select(i=>i%2==0)),
            "40 rapid toggles serialize without lost presses or incorrect state");
        Check(count>0,"Dispatcher responsive during burst of slow toggles");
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
                Check(vm.Confirmations.Error=="" && vm.Confirmations.LastPlayedKind==(vm.Audio.Muted?"off":"on") && vm.Confirmations.IsPlaying,"Hidden bind starts matching sound "+i);
                Pump();Check(overlay.IsVisible && overlay.Opacity>.1,"Hidden bind displays MIC ON/OFF overlay "+i);
            }
        } finally {
            vm.Toggled-=Confirm;overlay.Close();
            if(vm.Audio.Available && vm.Audio.Muted!=original)WaitFor(vm.Audio.ToggleAsync());
            var restore=JsonSerializer.Deserialize<AppSettings>(saved)!;
            foreach(var property in typeof(AppSettings).GetProperties())property.SetValue(vm.Settings,property.GetValue(restore));
        }
        Check(vm.Audio.Muted==original,"Hidden feedback test restores original mute");
    }
    // Developer-only preview, outside the shipped application and its random scheduler.
    static int PreviewEmotions(bool snapshotOnly=false)
    {
        var app=new System.Windows.Application();
        var panel=new StackPanel {Margin=new Thickness(24)};
        panel.Children.Add(new TextBlock {Text="Предпросмотр для автора · не влияет на случайные события",FontSize=18,Foreground=Brushes.White});
        var row=new WrapPanel();panel.Children.Add(row);
        var arts=new System.Collections.Generic.List<BeautifulMascot>();
        foreach(string emotion in new[]{"Joy","Hop","Wander","Confetti","Golden"}) {
            var column=new StackPanel {Margin=new Thickness(12)};
            var art=new BeautifulMascot {Kind="Claude",Width=120,Height=130,Emotion=emotion};arts.Add(art);column.Children.Add(art);
            column.Children.Add(new TextBlock {Text=emotion,Foreground=Brushes.White,TextAlignment=TextAlignment.Center});row.Children.Add(column);
        }
        var window=new Window {Title="MicMute · предпросмотр эмоций",Content=panel,Width=850,Height=280,Background=new SolidColorBrush(Color.FromRgb(24,27,32))};
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var timer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(33)};
        timer.Tick+=(_,_)=>{double t=clock.Elapsed.TotalSeconds;foreach(var art in arts){art.AnimationPhase=t;art.EmotionProgress=(t%4)/4;art.Jump=art.Emotion=="Hop"?(t%1):0;art.Wave=art.Emotion=="Joy"?(t%1):0;}};
        window.Show();window.UpdateLayout();Pump();
        foreach(var art in arts)art.EmotionProgress=.5;
        window.UpdateLayout();
        var bmp=new RenderTargetBitmap(850,280,96,96,PixelFormats.Pbgra32);bmp.Render(window);
        Directory.CreateDirectory("artifacts");var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("artifacts/emotions-preview.png"))encoder.Save(f);
        SaveGoldenStoryboard();
        SaveMicrophonePreview();
        if(snapshotOnly){window.Close();app.Shutdown();return 0;}
        timer.Start();window.Closed+=(_,_)=>timer.Stop();app.Run();return 0;
    }
    static void SaveMicrophonePreview()
    {
        var row=new StackPanel {Orientation=Orientation.Horizontal,Background=new SolidColorBrush(Color.FromRgb(28,33,45))};
        foreach(var art in new BeautifulMascot[] {
            new(), new(){AnimationsEnabled=false,Muted=true},new(){Emotion="Joy",Wave=.38},
            new(){Typing=true,LookY=1},new(){Emotion="Golden",EmotionProgress=.86}
        }) {
            art.Width=160;art.Height=160;art.Margin=new Thickness(4,20,4,20);
            row.Children.Add(art);
        }
        row.Measure(new Size(840,200));row.Arrange(new Rect(0,0,840,200));row.UpdateLayout();
        var bitmap=new RenderTargetBitmap(840,200,96,96,PixelFormats.Pbgra32);
        bitmap.Render(row);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create("artifacts/microphone-preview.png");encoder.Save(file);
    }
    static void SaveGoldenStoryboard()
    {
        double[] times={0,.12,.20,.33,.46,.59,.72,.80,.92,1};
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()) {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(24,27,32)),null,new Rect(0,0,1200,330));
            foreach(string kind in new[]{"Claude","Микрофон"}) {
                int row=kind=="Claude"?0:1;
                for(int i=0;i<times.Length;i++) {
                    var art=new BeautifulMascot {Kind=kind,Emotion="Golden",EmotionProgress=times[i],Width=112,Height=120};
                    art.Measure(new Size(112,120));art.Arrange(new Rect(0,0,112,120));art.UpdateLayout();
                    var frame=new RenderTargetBitmap(112,120,96,96,PixelFormats.Pbgra32);frame.Render(art);
                    dc.DrawImage(frame,new Rect(i*120,row*165,112,120));
                    var label=new FormattedText($"{times[i]:0.00}",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),13,Brushes.White,1);
                    dc.DrawText(label,new Point(i*120+40,row*165+125));
                }
            }
        }
        var bmp=new RenderTargetBitmap(1200,330,96,96,PixelFormats.Pbgra32);bmp.Render(sheet);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using var file=File.Create("artifacts/golden-storyboard.png");png.Save(file);
    }
    static int count;
    static void Check(bool ok,string message) { if(!ok)throw new Exception(message); Console.WriteLine("PASS: "+message);count++; }
    [STAThread] static int Main(string[] args)
    {
        try {
            AppContext.SetData("MicMute.TestDirectory",Directory.CreateTempSubdirectory("MicMute-tests-").FullName);
            if(args.Contains("--preview-emotions"))return PreviewEmotions(args.Contains("--snapshot-only"));
            var serialized=JsonSerializer.Serialize(new AppSettings { Theme="Glass",WidgetEnabled=true,HotkeyKey=0x77 });
            var restored=JsonSerializer.Deserialize<AppSettings>(serialized)!;
            Check(restored.Theme=="Glass" && restored.WidgetEnabled && restored.HotkeyKey==0x77,"JSON settings roundtrip");
            using var audio=new AudioService(); audio.Refresh();
            Check(audio.Devices.Select(d=>d.Id).Distinct().Count()==audio.Devices.Count,"Capture endpoint IDs are unique");
            Console.WriteLine($"INFO: {audio.Devices.Count} capture endpoints, available={audio.Available}");
            using(var system=new NAudio.CoreAudioApi.MMDeviceEnumerator()) {
                const NAudio.CoreAudioApi.DataFlow input=NAudio.CoreAudioApi.DataFlow.Capture;
                const NAudio.CoreAudioApi.Role role=NAudio.CoreAudioApi.Role.Multimedia;
                if(system.HasDefaultAudioEndpoint(input,role)) {
                    using var expected=system.GetDefaultAudioEndpoint(input,role);
                    Check(audio.Available && audio.PreferredId=="" && audio.SelectedId==expected.ID,
                        "Automatic mode matches the Windows default capture endpoint");
                    int updates=0;
                    audio.StateChanged+=()=>updates++;
                    for(int i=0;i<8;i++) {
                        var read=audio.PollAsync(false);
                        while(!read.IsCompleted)Pump();
                        read.GetAwaiter().GetResult();
                    }
                    Check(audio.Available && audio.SelectedId==expected.ID && audio.Peak==0 && updates==0,
                        "Stable background polling produces no redundant UI refreshes");
                } else Check(!audio.Available,"No automatic fallback without a default input");
            }
            audio.Select("MicMute-test-missing-endpoint");
            audio.Refresh();
            Check(!audio.Available && audio.PreferredId=="MicMute-test-missing-endpoint","Refresh preserves missing manual endpoint");
            Check(!audio.Available && !WaitFor(audio.ToggleAsync()) && audio.Error.Length>0,"Unavailable endpoint cannot report successful mute");
            if(args.Contains("--hardware")) {
                audio.Select(audio.Devices.FirstOrDefault()?.Id ?? ""); if(!audio.Available) throw new Exception("Hardware test requires a microphone");
                bool original=audio.Muted;
                try { Check(WaitFor(audio.ToggleAsync()) && audio.Muted!=original,"Core Audio mute write/readback"); var poll=audio.PollAsync();while(!poll.IsCompleted)Pump();poll.GetAwaiter().GetResult(); Check(audio.Muted!=original,"Core Audio state stays synchronized"); }
                finally { if(audio.Available && audio.Muted!=original) WaitFor(audio.ToggleAsync()); }
                Check(audio.Muted==original,"Original microphone state restored");
            }
            Check(Enumerable.Range(0,100).Count(i=>MascotBehavior.ChooseEmotion(i)=="Golden")==1,"Exactly one of 100 equally likely outcomes is golden");
            foreach(double contact in new[]{0.0,.12,GoldenEmotion.Release,GoldenEmotion.Catch,.80,1.0}) {
                var p=GoldenEmotion.Sample(contact);
                Check(Math.Abs(p.Coin.X-p.Palm.X)<.001 && Math.Abs(p.Coin.Y+5-p.Palm.Y)<.001,"Coin rests on palm at contact phase "+contact);
            }
            var poses=Enumerable.Range(0,1001).Select(i=>GoldenEmotion.Sample(i/1000.0)).ToArray();
            Check(poses.All(p=>p.Coin.Y>=4.5 && p.Coin.X+4.6<64),"Golden coin stays inside drawing bounds including rim");
            Check(poses.Zip(poses.Skip(1),(a,b)=>(a.Coin-b.Coin).Length).Max()<.25,"Golden trajectory is continuous without a catch teleport");
            var apex=GoldenEmotion.Sample((GoldenEmotion.Release+GoldenEmotion.Catch)/2);
            Check(apex.Coin.Y<10 && apex.Palm.Y-apex.Coin.Y>18 && apex.Grip==0,"Coin rises above head while palm stays open below");
            Check(GoldenEmotion.Sample(.80).Palm.Y>GoldenEmotion.Sample(GoldenEmotion.Catch).Palm.Y && GoldenEmotion.Sample(.80).Grip>.99,"Hand cushions and closes after catch");
            var random=new Random(42);var delays=Enumerable.Range(0,10000).Select(_=>MascotBehavior.NextDelay(random).TotalSeconds).ToArray();
            Check(delays.All(d=>d>=30&&d<=180)&&delays.Contains(30)&&delays.Contains(180),"Emotion intervals cover 30–180 seconds only");
            Check(MascotBehavior.KindPhrases.Length>=28 && MascotBehavior.KindPhrases.All(p=>!p.Contains("микрофон",StringComparison.OrdinalIgnoreCase)&&!p.Contains("молни",StringComparison.OrdinalIgnoreCase)),"Kind phrase bank contains no microphone or zipper comments");
            Check(MascotBehavior.Welcome(8,true,TimeSpan.FromMinutes(3)).Contains("утро")&&!MascotBehavior.Welcome(8,false,TimeSpan.FromMinutes(3)).Contains("утро")&&!MascotBehavior.Welcome(8,true,TimeSpan.FromHours(3)).Contains("утро"),"Morning welcome requires recent boot and startup launch");
            Check(MascotBehavior.MayBeBedtime(23,6,2,TimeSpan.FromSeconds(10))&&!MascotBehavior.MayBeBedtime(12,6,2,TimeSpan.FromSeconds(10))&&!MascotBehavior.MayBeBedtime(23,6,5,TimeSpan.FromSeconds(10))&&!MascotBehavior.MayBeBedtime(23,6,2,TimeSpan.FromMinutes(5)),"Bedtime heuristic requires night and rapid window closures");
            Check(MascotBehavior.MoveTowards(10,100,2)==12&&MascotBehavior.MoveTowards(10,11,2)==11,"Walking speed limited without overshoot");
            var dialogue=new MascotDialogue(new Random(5));
            var allLines=new HashSet<string>();
            foreach(var (kind,occasion,size) in new[]{
                ("Claude","Click",8),("Микрофон","Click",8),("Claude","Joy",4),("Claude","Hop",4),
                ("Claude","Confetti",4),("Claude","Wander",4),("Claude","Support",28)
            }) {
                var drawn=Enumerable.Range(0,size).Select(_=>dialogue.Next(kind,occasion)).ToArray();
                Check(drawn.All(line=>allLines.Add(line) && !line.Contains("микрофон",StringComparison.OrdinalIgnoreCase)
                    && !line.Contains("молни",StringComparison.OrdinalIgnoreCase)) && drawn[^1]!=dialogue.Next(kind,occasion),
                    $"Unique friendly lines across cycles: {kind} {occasion}");
            }
            foreach(bool muted in new[]{false,true}) {using var voice=new NAudio.Wave.WaveFileReader(SoundService.PrepareMascotSound(muted));Check(voice.TotalTime.TotalSeconds>.25&&voice.TotalTime.TotalSeconds<.5,"Pet voice WAV decodes: "+muted);}
            var app=new System.Windows.Application();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
            VerifyRapidToggle();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/MicMute;component/Views/Styles.xaml")});
            using var vm=new MainViewModel();
            Check(vm.Settings.FollowWindowsDefault && vm.Audio.PreferredId=="","Default mode on first launch");
            vm.Select("MicMute-test-missing-endpoint");
            using(var reopened=new MainViewModel())
                Check(!reopened.Settings.FollowWindowsDefault && !reopened.Audio.Available && reopened.Audio.PreferredId=="MicMute-test-missing-endpoint","Manual input persists after restart");
            vm.Select("");
            using(var reopened=new MainViewModel())
                Check(reopened.Settings.FollowWindowsDefault && reopened.Audio.PreferredId=="","Automatic mode persists after restart");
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
                Check(received==3 && typing.Text.Length==3,"Disabled binding leaves typing intact");
                hotkeys.ObserveTyping=true;Check(hotkeys.Register(false,0,0),"Typing observer works with binding disabled");
                keybd_event(0x41,0,0,UIntPtr.Zero);keybd_event(0x41,0,2,UIntPtr.Zero);Pump();
                Check(hotkeys.LastTypingTick>0&&typing.Text.Length==4&&received==3,"Typing records timestamp only and does not consume input or toggle");
                hotkeys.ObserveTyping=false;hotkeys.Register(false,0,0);editor.Close();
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
                for(int page=0;page<8;page++) {window.ShowPage(page);window.UpdateLayout();}
                Check(true,"All settings pages render: "+theme);
            }
            vm.Settings.Theme="Glass";ThemeService.Apply(vm.Settings,window);window.ShowPage(2);window.UpdateLayout();Pump();
            var presets=Find<ComboBox>(window).First();presets.IsDropDownOpen=true;Pump();
            var popup=(System.Windows.Controls.Primitives.Popup)presets.Template.FindName("PART_Popup",presets);
            Check(popup.IsOpen && popup.Child is Border surface && ((SolidColorBrush)surface.Background).Color.A>=240,"Glass preset popup has readable independent surface");
            Check(popup.Child is FrameworkElement popupSurface && popupSurface.ActualWidth>=presets.ActualWidth-2,"Glass popup follows picker width");presets.IsDropDownOpen=false;
            vm.Settings.Theme="Custom";vm.Settings.CustomBackground="#123456";vm.Settings.CustomPanel="#234567";vm.Settings.CustomText="#FFFFFF";ThemeService.Apply(vm.Settings,window);
            Check(((SolidColorBrush)app.Resources["WindowBrush"]).Color==Color.FromRgb(18,52,86),"Custom background applied");
            Check(ThemeService.ValidColor("not a color","#141820")=="#141820","Invalid custom color safely falls back");
            var personal=new AppSettings {OnVolume=.2,OffVolume=.8,Volume=.5,OnPreset="Click",OffPreset="Glass",MascotsEnabled=true};
            personal.Mascots.Add(new MascotSettings {Kind="Claude",X=120,Y=240});
            var roundtrip=JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(personal))!;
            Check(roundtrip.Mascots.Count==2&&roundtrip.Mascots[1].Y==240&&roundtrip.OffPreset=="Glass"&&roundtrip.OnVolume==.2,"Personalization and pet anchors roundtrip");
            Check(Math.Abs(SoundService.ResolveVolume("on",personal)-.1)<.001&&Math.Abs(SoundService.ResolveVolume("off",personal)-.4)<.001,"On/off playback volumes are independent");
            Check(MascotWindow.Greeting(8).Contains("утро")&&MascotWindow.Greeting(14).Contains("день")&&MascotWindow.Greeting(20).Contains("вечер"),"Pet greetings follow local time");
            var savedPets=vm.Settings.Mascots;vm.Settings.Mascots=new(){new(){Kind="Микрофон"},new(){Kind="Claude"},new(){Kind="ChatGPT"}};vm.Settings.MascotsEnabled=true;vm.Settings.MascotWalking=false;
            using(var pets=new MascotService(vm)) {
                pets.Configure();Pump();Check(pets.Count==2 && vm.Settings.Mascots.All(p=>p.Kind!="ChatGPT"),"Retired ChatGPT removed; two pets visible");pets.Configure();Check(pets.Count==2,"Reapplying preferences does not duplicate pets");
                var petWindow=app.Windows.OfType<MascotWindow>().First();petWindow.Say("Проверка фразы");Check(petWindow.CurrentPhrase=="Проверка фразы"&&petWindow.PhraseVisible,"Pet phrase displayed");
                petWindow.React(true,preservePhrase:true);
                Check(petWindow.CurrentPhrase=="Проверка фразы","Automatic reaction preserves visible speech");
                foreach(string mode in new[]{"Сердитые","Про микрофон","Любые","Добрые"}) {
                    vm.Settings.MascotPhraseMode=mode;
                    for(int i=0;i<30;i++){petWindow.React(i%2==0);Check(MascotBehavior.KindPhrases.Contains(petWindow.CurrentPhrase),"Legacy phrase mode produces only kind phrases: "+mode);}
                }
                foreach(var line in allLines) {
                    petWindow.Say(line);
                    petWindow.UpdateLayout();
                    var label=Find<System.Windows.Controls.TextBlock>(petWindow).First(t=>t.Text==line);
                    Check(label.ActualHeight<=48.1,"Pet line fits in three rows: "+line);
                }
                petWindow.React(false,true);
                petWindow.UpdateLayout();
                var scheduled=typeof(MascotWindow).GetField("nextEmotion",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                scheduled.SetValue(petWindow,DateTime.UtcNow.AddSeconds(-1));
                petWindow.Tick(.033,false);
                double wait=((DateTime)scheduled.GetValue(petWindow)!-DateTime.UtcNow).TotalSeconds;
                Check(petWindow.CurrentEmotion!="Idle"&&wait>=29&&wait<=180,"Due emotion plays and schedules another within three minutes");
                vm.Settings.MascotTyping=true;petWindow.Tick(.033,false,null,true);
                Check(Find<BeautifulMascot>(petWindow).First().Typing,"Pet displays keyboard during typing activity");
                petWindow.Tick(.033,false,null,false);Check(!Find<BeautifulMascot>(petWindow).First().Typing,"Pet puts keyboard away after typing stops");
                petWindow.Pet.X=160;petWindow.Pet.Y=180;pets.Configure();Check(petWindow.AnchorX==160&&petWindow.AnchorY==180,"Pet anchor changes apply without duplicate windows");
                Directory.CreateDirectory("artifacts");
                var petsBmp=new RenderTargetBitmap(204,140,96,96,PixelFormats.Pbgra32);petsBmp.Render(petWindow);var petsEncoder=new PngBitmapEncoder();petsEncoder.Frames.Add(BitmapFrame.Create(petsBmp));using(var f=File.Create("artifacts/mascot-preview.png"))petsEncoder.Save(f);
                double y=petWindow.AnchorY;petWindow.Tick(1,false);Check(petWindow.Top==y,"Pet movement stays on pinned horizontal line");
                vm.Settings.MascotFollowCursor=true;
                var farRight=petWindow.PointToScreen(new Point(700,110));for(int j=0;j<10;j++)petWindow.Tick(.1,false,farRight);
                Check(petWindow.GazeX>.8,"Pet gaze follows real screen cursor coordinates");
                vm.Settings.MascotFollowCursor=false;for(int j=0;j<60;j++)petWindow.Tick(.033,false,farRight);
                Check(Math.Abs(petWindow.GazeX)<.05,"Disabled cursor following returns gaze to center");
                vm.Audio.Select("MicMute-test-missing-endpoint");petWindow.UpdateState();petWindow.Tick(.033,false);
                Check(!vm.Audio.Available&&!petWindow.IsTalking,"Unavailable microphone never opens mouth");
                vm.Settings.MascotAnimations=false;vm.Settings.MascotWalking=true;petWindow.Left+=35;double frozenX=petWindow.Left;
                for(int j=0;j<30;j++)petWindow.Tick(.033,false);
                Check(petWindow.Left==frozenX,"Disabling animations freezes displaced pet");
                var stillArt=new BeautifulMascot {AnimationsEnabled=false};stillArt.Muted=true;
                Check(!stillArt.HasAnimatedProperties,"Disabled animations suppress mute pulse");
                vm.Settings.MascotAnimations=true;
                vm.Settings.MascotPhrases=false;petWindow.Say("Не показывать");petWindow.UpdateState();Check(!petWindow.PhraseVisible,"Phrases can be disabled");
                vm.Settings.MascotPhrases=true;vm.Settings.DisableVisuals=true;pets.Configure();Check(pets.Count==0,"Global visual switch removes all pets");vm.Settings.DisableVisuals=false;
            }
            vm.Audio.Select("");
            vm.Settings.Mascots=savedPets;vm.Settings.MascotsEnabled=false;
            vm.Settings.Theme="Black"; vm.Settings.Animations=false;vm.Settings.Opacity=1;ThemeService.Apply(vm.Settings,window);window.ShowPage(0);window.UpdateMeter();window.UpdateLayout();Pump();
            var widget=new CompanionWindow(vm,true);widget.Configure();widget.Show();widget.Update();widget.Close();
            var overlay=new CompanionWindow(vm,false);overlay.Configure();overlay.ShowStatus();overlay.Close();
            Check(true,"Widget and overlay native windows instantiate");
            window.ShowPage(0);window.UpdateLayout();Pump();
            var deviceCombo=Find<ComboBox>(window).First();deviceCombo.IsDropDownOpen=true;Pump();
            Check(deviceCombo.Items.Count>=vm.Audio.Devices.Count+1 && deviceCombo.IsDropDownOpen && ((AudioDevice)deviceCombo.Items[0]).Id=="","Themed microphone picker opens with live devices");
            deviceCombo.IsDropDownOpen=false;
            Check(deviceCombo.SelectedIndex==0,"Windows default is shown as the selected option");
            if(vm.Audio.Devices.Count>0) {
                var oldRead=vm.Audio.PollAsync();
                deviceCombo.SelectedIndex=1;
                while(!oldRead.IsCompleted)Pump();
                oldRead.GetAwaiter().GetResult();
                Check(vm.Audio.PreferredId==vm.Audio.Devices[0].Id && !vm.Settings.FollowWindowsDefault && vm.Audio.SelectedId==vm.Audio.PreferredId,"Picker pins a microphone even with a pending read");
                deviceCombo.SelectedIndex=0;
                Check(vm.Audio.PreferredId=="" && vm.Settings.FollowWindowsDefault,"Picker restores automatic selection");
            }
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
            for(int i=0;i<40;i++)animatedOverlay.ShowStatus();
            Check(animatedOverlay.IsVisible && animatedOverlay.Opacity>.5,"Rapid presses keep overlay visible without restarting fade");
            for(int i=0;i<10;i++)Pump();
            Check(!animatedOverlay.IsVisible,"Animated overlay hides after configured duration");
            animatedOverlay.ShowStatus();Pump();Pump();
            Check(animatedOverlay.IsVisible && animatedOverlay.Opacity>.1,"Overlay reappears after previous fade out in tray");
            animatedOverlay.Close();
            if(args.Contains("--hardware")) VerifyHiddenFeedback(vm,window);
            window.Show();vm.Settings.Animations=false;
            string output=Path.GetFullPath("artifacts");Directory.CreateDirectory(output);
            window.ShowPage(7);window.UpdateLayout();Pump();
            Check(!window.MeterVisible,"Meter off outside home");
            window.Hide();
            window.ShowPage(0);
            Check(!window.MeterVisible,"Meter off in tray");
            window.Show();
            Check(window.MeterVisible,"Meter active on home");
            window.ShowPage(7);window.UpdateLayout();Pump();
            var settingsBmp=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);settingsBmp.Render(window);var settingsEncoder=new PngBitmapEncoder();settingsEncoder.Frames.Add(BitmapFrame.Create(settingsBmp));using(var f=File.Create(Path.Combine(output,"mascot-settings.png")))settingsEncoder.Save(f);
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
