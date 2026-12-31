using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MicMute.Models;
using MicMute.Services;
using MicMute.ViewModels;
namespace MicMute.Views;

// One small native, non-activating window per pet; no capture/recognition or extra process.
public sealed class MascotWindow : Window
{
    private readonly MainViewModel vm;
    public MascotSettings Pet { get; }
    private readonly BeautifulMascot art;
    private readonly Border bubble;
    private readonly TextBlock phrase;
    private Point down,origin;
    private bool dragging,moved;
    private double jelly,jellyVelocity,dragImpulse;
    private Point lastDrag;
    private DateTime phraseUntil;
    private double phase,walkTarget;
    private DateTime nextWalk=DateTime.UtcNow.AddSeconds(5),nextEmotion=DateTime.UtcNow+MascotBehavior.NextDelay(Random.Shared),emotionStart;
    private string emotion="Idle";
    public string CurrentEmotion=>emotion;
    public double GazeX=>art.LookX;
    public bool IsTalking=>art.Talking;
    private readonly MascotDialogue dialogue;
    private DateTime voiceUntil;
    public double AnchorX { get; private set; }
    public double AnchorY { get; private set; }
    public string CurrentPhrase => phrase.Text;
    public bool PhraseVisible => bubble.Visibility==Visibility.Visible;
    public event Action? Clicked;
    public void Configure(int index)
    {
        var work=SystemParameters.WorkArea;
        double x=Pet.X==double.MinValue?work.Right-Width-index*215:Pet.X;
        double y=Pet.Y==double.MinValue?work.Bottom-Height:Pet.Y;
        bool relocated=!IsLoaded||Math.Abs(x-AnchorX)>.1||Math.Abs(y-AnchorY)>.1;
        AnchorX=x;AnchorY=y;ClampToScreen();
        if(relocated){Left=AnchorX;Top=AnchorY;walkTarget=0;InvalidateBounds();}
        UpdateState();
    }
    public MascotWindow(MainViewModel vm,MascotSettings pet,int index,MascotDialogue? dialogue=null)
    {
        this.dialogue=dialogue??new MascotDialogue(Random.Shared);
        this.vm=vm;Pet=pet;Width=204;Height=140;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        var grid=new Grid();
        phrase=new TextBlock {FontSize=13,LineHeight=16,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=182};
        bubble=new Border {HorizontalAlignment=HorizontalAlignment.Center,Background=new SolidColorBrush(Color.FromArgb(246,30,35,44)),BorderBrush=new SolidColorBrush(Color.FromArgb(70,255,255,255)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),Padding=new Thickness(9,5,9,5),Child=phrase,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        bubble.Effect=new System.Windows.Media.Effects.DropShadowEffect {BlurRadius=12,ShadowDepth=2,Opacity=.35,Color=Colors.Black};
        grid.Children.Add(bubble);
        art=new BeautifulMascot {Kind=pet.Kind,Width=70,Height=72,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand};grid.Children.Add(art);Content=grid;
        ToolTip="Перетащите питомца · клик — реакция";
        art.MouseLeftButtonDown+=(_,e)=>{down=PointToScreen(e.GetPosition(this));origin=new Point(Left,Top);lastDrag=down;dragImpulse=0;dragging=true;moved=false;art.CaptureMouse();e.Handled=true;};
        art.MouseMove+=(_,e)=>{if(!dragging)return;var p=PointToScreen(e.GetPosition(this));var source=PresentationSource.FromVisual(this);var delta=source?.CompositionTarget?.TransformFromDevice.Transform(p-down) ?? p-down;if(delta.Length>4)moved=true;if(moved){dragImpulse=Math.Clamp((p.X-lastDrag.X)*.012,-1,1);lastDrag=p;Left=origin.X+delta.X;Top=origin.Y+delta.Y;}};
        art.MouseLeftButtonUp+=(_,e)=>{if(!dragging)return;dragging=false;art.ReleaseMouseCapture();if(moved){AnchorX=Left;AnchorY=Top;ClampToScreen();Pet.X=AnchorX;Pet.Y=AnchorY;InvalidateBounds();vm.Save();}else {React(vm.Audio.Muted,true);Wave();Clicked?.Invoke();}e.Handled=true;};
        art.LostMouseCapture+=(_,_)=>dragging=false;
        SourceInitialized+=(_,_)=>{var helper=new WindowInteropHelper(this);int style=GetWindowLong(helper.Handle,-20);SetWindowLong(helper.Handle,-20,style|0x08000000|0x80);};
        var work=SystemParameters.WorkArea;
        AnchorX=pet.X==double.MinValue ? work.Right-Width-index*215 : pet.X;
        AnchorY=pet.Y==double.MinValue ? work.Bottom-Height : pet.Y;
        ClampToScreen();Left=AnchorX;Top=AnchorY;UpdateState();
        Loaded+=(_,_)=>{ClampToScreen();Left=AnchorX;Top=AnchorY;};
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd,int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    private void ClampToScreen()
    {
        // Convert the selected physical monitor work area to this HWND's DIP coordinates.
        var transform=PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var center=transform;center.Invert();var physical=center.Transform(new Point(AnchorX+Width/2,AnchorY+Height/2));
        var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)physical.X,(int)physical.Y)).WorkingArea;
        var tl=transform.Transform(new Point(area.Left,area.Top));var br=transform.Transform(new Point(area.Right,area.Bottom));
        AnchorX=double.IsFinite(AnchorX)?Math.Clamp(AnchorX,tl.X,Math.Max(tl.X,br.X-Width)):tl.X;
        AnchorY=double.IsFinite(AnchorY)?Math.Clamp(AnchorY,tl.Y,Math.Max(tl.Y,br.Y-Height)):tl.Y;
    }
    public void UpdateState() {art.AnimationsEnabled=vm.Settings.MascotAnimations;if(!art.AnimationsEnabled)art.BeginAnimation(BeautifulMascot.PulseProperty,null);art.Muted=vm.Audio.Muted;art.Available=vm.Audio.Available;if(!vm.Settings.MascotPhrases)bubble.Visibility=Visibility.Collapsed;}
    private DateTime waveStart=DateTime.MinValue,jumpStart=DateTime.MinValue;
    public void Wave() => waveStart=DateTime.UtcNow;
    public void Jump() => jumpStart=DateTime.UtcNow;
    private static double Progress(DateTime start,double seconds) { double t=(DateTime.UtcNow-start).TotalSeconds/seconds; return t<=0 || t>=1 ? 0 : t; }
    public static string Greeting(int hour)=>hour<6 ? "Доброй ночи! Береги сон 🌙" : hour<12 ? "Доброе утро! ☀" : hour<18 ? "Добрый день! Удачи тебе" : "Добрый вечер! Отдыхай тоже";
    public void Say(string text)
    {
        if(!vm.Settings.MascotPhrases)return;
        phrase.Text=text;bubble.Visibility=Visibility.Visible;phraseUntil=DateTime.UtcNow.AddSeconds(Math.Clamp(2+text.Length*.068,3,6));
    }
    public void React(bool muted,bool clicked=false,bool preservePhrase=false)
    {
        UpdateState();
        if(vm.Settings.MascotAnimations)Jump();
        if(vm.Settings.MascotPhrases && (!preservePhrase || !PhraseVisible))
            Say(dialogue.Next(Pet.Kind,clicked?"Click":"Support"));
    }
    private readonly TranslateTransform bounce = new();
    private (double left, double right) horizontalBounds;
    private bool boundsValid;
    public void InvalidateBounds() => boundsValid = false;
    public bool NeedsFastTick { get; private set; }
    public void Tick(double elapsed,bool playing,Point? screenCursor=null,bool typing=false)
    {
        if(PhraseVisible && (!vm.Settings.MascotPhrases || DateTime.UtcNow>phraseUntil))bubble.Visibility=Visibility.Collapsed;
        var now=DateTime.UtcNow;
        bool animate=vm.Settings.MascotAnimations;
        elapsed=Math.Clamp(elapsed,0,.1);
        if(animate)phase+=elapsed;
        double targetJelly=dragging?dragImpulse:0;
        jellyVelocity+=((targetJelly-jelly)*100-jellyVelocity*11)*elapsed;
        jelly=Math.Clamp(jelly+jellyVelocity*elapsed,-1,1);
        dragImpulse*=Math.Exp(-elapsed*8);
        art.DragStretch=animate?jelly:0;
        art.Typing=animate&&typing&&!dragging;
        if(dragging){NeedsFastTick=animate;art.AnimationPhase=phase;return;}
        if(!boundsValid) {
            var transform=PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var inverse=transform;inverse.Invert();var screenPoint=inverse.Transform(new Point(AnchorX+Width/2,AnchorY+Height/2));
            var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)screenPoint.X,(int)screenPoint.Y)).WorkingArea;
            horizontalBounds=(transform.Transform(new Point(area.Left,area.Top)).X,transform.Transform(new Point(area.Right,area.Bottom)).X);
            boundsValid=true;
        }
        if(animate&&now>=nextEmotion) {
            emotion=MascotBehavior.ChooseEmotion(Random.Shared.Next(100));emotionStart=now;
            nextEmotion=now+MascotBehavior.NextDelay(Random.Shared);
            if(emotion=="Hop")Jump();
            if(emotion=="Joy")Wave();
            if(emotion!="Golden" && vm.Settings.MascotPhrases && !PhraseVisible)
                Say(dialogue.Next(Pet.Kind,emotion));
        }
        double progress=(now-emotionStart).TotalSeconds/4;
        if(progress>=1||!animate){emotion="Idle";progress=0;}
        art.EmotionProgress=progress;
        if(animate&&vm.Settings.MascotWalking&&now>=nextWalk) {
            walkTarget=Random.Shared.NextDouble()*160-80;
            nextWalk=now.AddSeconds(Random.Shared.Next(7,19));
        }
        if(emotion=="Golden" || art.Typing)walkTarget=Left-AnchorX;
        double target=AnchorX+(animate&&vm.Settings.MascotWalking?walkTarget:0);
        target=Math.Clamp(target,horizontalBounds.left,Math.Max(horizontalBounds.left,horizontalBounds.right-Width));
        double next=animate&&vm.Settings.MascotWalking?MascotBehavior.MoveTowards(Left,target,elapsed*22):Left;
        bool walking=Math.Abs(next-Left)>.05;
        if(walking)Left=next;
        art.Emotion=walking && emotion=="Idle" ? "Wander" : emotion;
        if(Math.Abs(Top-AnchorY)>.5)Top=AnchorY;
        double gx=0,gy=0;
        if(vm.Settings.MascotFollowCursor&&screenCursor is Point cursor) {
            var local=PointFromScreen(cursor);
            gx=Math.Clamp((local.X-Width/2)/180,-1,1);gy=Math.Clamp((local.Y-(Height-38))/140,-1,1);
        }
        double smoothing=1-Math.Exp(-elapsed*12);
        art.LookX+=(gx-art.LookX)*smoothing;art.LookY+=(gy-art.LookY)*smoothing;
        if(vm.Settings.MascotLipSync&&vm.Audio.Available&&!vm.Audio.Muted&&vm.Audio.Peak>.025)voiceUntil=now.AddMilliseconds(160);
        art.Talking=vm.Settings.MascotLipSync&&vm.Audio.Available&&!vm.Audio.Muted&&now<voiceUntil;
        double offset=animate ? (playing||emotion=="Hop" ? -Math.Abs(Math.Sin(phase*7))*10 : walking ? -Math.Abs(Math.Sin(phase*9))*1.8 : 0):0;
        if(Math.Abs(bounce.Y-offset)>.1)bounce.Y=offset;
        if(!ReferenceEquals(art.RenderTransform,bounce))art.RenderTransform=bounce;
        art.AnimationPhase=phase;
        art.Wave=animate?Progress(waveStart,1.1):0;art.Jump=animate?Progress(jumpStart,.5):0;
        NeedsFastTick=animate && (walking || playing || art.Typing || art.Talking || emotion!="Idle" ||
            art.Wave>0 || art.Jump>0 || Math.Abs(jelly)>.005 || Math.Abs(jellyVelocity)>.05 ||
            Math.Abs(gx-art.LookX)+Math.Abs(gy-art.LookY)>.02);
    }
}
