using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MicMute.Services;

namespace MicMute.Views;

// Два плюшевых характера: микрофон и глиняное существо Claude.
public sealed class BeautifulMascot : FrameworkElement
{
    private bool muted, available = true, talking;
    private string kind = "Микрофон";
    private double phase, wave, jump;
    private double lookX,lookY,emotionProgress;
    private string emotion="Idle";
    private double dragStretch;
    private bool typing;
    public double DragStretch { get=>dragStretch; set {if(Math.Abs(value-dragStretch)<.002)return;dragStretch=value;InvalidateVisual();} }
    public bool Typing { get=>typing; set {if(typing==value)return;typing=value;InvalidateVisual();} }
    public double LookX { get=>lookX; set {double delta=Math.Abs(value-lookX);lookX=value;if(delta>.001)InvalidateVisual();} }
    public double LookY { get=>lookY; set {double delta=Math.Abs(value-lookY);lookY=value;if(delta>.001)InvalidateVisual();} }
    public bool AnimationsEnabled { get; set; } = true;
    public string Emotion { get=>emotion; set {if(emotion==value)return;emotion=value;InvalidateVisual();} }
    public double EmotionProgress { get=>emotionProgress; set {if(Math.Abs(value-emotionProgress)<.005)return;emotionProgress=value;InvalidateVisual();} }

    public bool Muted
    {
        get => muted;
        set { if (muted == value) return; muted = value; InvalidateVisual(); if(AnimationsEnabled)Pulse(); }
    }

    public bool Available
    {
        get => available;
        set { if (available == value) return; available = value; InvalidateVisual(); }
    }

    public bool Talking
    {
        get => talking;
        set { if (talking == value) return; talking = value; InvalidateVisual(); }
    }

    public string Kind
    {
        get => kind;
        set { if (kind == value) return; kind = value; InvalidateVisual(); }
    }

    // 0..1 — прогресс взмаха рукой (питомец «машет»). 0 — стоит спокойно.
    public double Wave
    {
        get => wave;
        set { if (wave==value || (value!=0 && Math.Abs(wave-value)<.005)) return; wave = value; InvalidateVisual(); }
    }

    // 0..1 — прогресс прыжка. 0 — на земле.
    public double Jump
    {
        get => jump;
        set { if (jump==value || (value!=0 && Math.Abs(jump-value)<.005)) return; jump = value; InvalidateVisual(); }
    }

    public double AnimationPhase
    {
        get => phase;
        set
        {
            // Перерисовываем только когда меняется видимая часть анимации.
            double normalized = value % 2;
            if (Math.Abs(normalized - phase) < 0.02) { phase = normalized; return; }
            phase = normalized;
            InvalidateVisual();
        }
    }

    public static readonly DependencyProperty PulseProperty =
        DependencyProperty.Register(nameof(PulseValue), typeof(double), typeof(BeautifulMascot),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double PulseValue { get => (double)GetValue(PulseProperty); set => SetValue(PulseProperty, value); }

    public BeautifulMascot()
    {
        Width = 68;
        Height = 70;
        SnapsToDevicePixels = true;
    }

    private void Pulse() => BeginAnimation(PulseProperty,
        new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(260))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        double scale = Math.Min(ActualWidth, ActualHeight) / 64.0;
        bool calm = !AnimationsEnabled || !available;
        double breath = calm ? 1 : 1 + 0.012 * Math.Sin(phase * Math.PI);
        double tilt = calm ? 0 : Math.Sin(phase * Math.PI * 2) * 1.2;
        double stretch=AnimationsEnabled?dragStretch:0;

        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.PushTransform(new ScaleTransform(breath*PulseValue,breath*PulseValue,32,61));
        dc.PushTransform(new RotateTransform(tilt+stretch*12, 32, 48));
        dc.PushTransform(new ScaleTransform(1+Math.Abs(stretch)*.12,1-Math.Abs(stretch)*.1,32,48));

        // Тень остаётся на земле, даже когда питомец прыгает.
        dc.DrawEllipse(Shadow, null, new Point(32, 61), 16, 3.4);

        if (jump > 0) dc.PushTransform(new TranslateTransform(0, -Math.Sin(jump * Math.PI) * 12));
        switch (kind)
        {
            case "Claude": DrawClaude(dc); break;
            default: DrawMicrophone(dc); break;
        }
        DrawEmotion(dc);
        if(typing && AnimationsEnabled && emotion!="Golden")DrawKeyboard(dc);
        if (jump > 0) dc.Pop();

        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    // ---------- Микрофон ----------

    private static readonly Brush Ink=Solid(26,35,54), Mint=Solid(87,247,203),
        Coral=Solid(255,104,121), Shell=Solid(247,249,255), Blush=Solid(255,148,165);
    private Brush Signal => !available ? Brushes.LightSlateGray : muted ? Coral : Mint;
    private static Pen Stroke(Brush brush,double width)
    {
        var pen=new Pen(brush,width) {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        pen.Freeze();
        return pen;
    }
    private static readonly Pen Outline=Stroke(Ink,1.8), Joint=Stroke(Brushes.SlateGray,3.2),
        Smile=Stroke(Mint,1.6), HappyEyes=Stroke(Mint,2.1), HappyMuted=Stroke(Coral,2.1);
    private DrawingGroup? cachedBody;
    private (bool Available,bool Muted) cachedState;

    private void DrawMicrophone(DrawingContext dc)
    {
        double step=emotion=="Wander"?Math.Sin(phase*Math.PI*4)*2.6:0;
        for(int side=-1;side<=1;side+=2) {
            double foot=32+side*8;
            dc.DrawLine(Joint,new Point(foot,47),new Point(foot,55+side*step));
            dc.DrawRoundedRectangle(Signal,Outline,new Rect(foot-6+side,53+side*step,12,6.5),3,3);
            if((typing && AnimationsEnabled && emotion!="Golden") || (side==1 && emotion=="Golden"))continue;
            double lift=side==1 && wave>0?Math.Sin(wave*Math.PI)*(12+4*Math.Sin(wave*Math.PI*6)):0;
            var hand=new Point(32+side*(23+lift*.16),43-lift);
            dc.DrawLine(Joint,new Point(32+side*17,37),hand);
            dc.DrawEllipse(Shell,Outline,hand,4.1,4.4);
        }
        if(cachedBody==null || cachedState!=(available,muted)) {
            var drawing=new DrawingGroup();
            using(var context=drawing.Open())DrawBody(context);
            drawing.Freeze();
            cachedBody=drawing;
            cachedState=(available,muted);
        }
        dc.DrawDrawing(cachedBody);
        DrawMicFace(dc);
    }

    private void DrawBody(DrawingContext dc)
    {
        // Enamel shell and grille of a vintage studio microphone.
        var enamel=new LinearGradientBrush(Colors.White,Color.FromRgb(172,187,209),90);
        enamel.GradientStops.Add(new GradientStop(Color.FromRgb(244,248,255),.56));
        dc.DrawRoundedRectangle(enamel,Outline,new Rect(13,4,38,47),16,16);
        for(int i=-2;i<=2;i++) {
            double y=8+Math.Abs(i)*1.3;
            dc.DrawRoundedRectangle(Ink,null,new Rect(30.5+i*5.3,y,3,17-y),1.5,1.5);
        }
        for(int side=-1;side<=1;side+=2) {
            double x=32+side*19;
            dc.DrawRoundedRectangle(Signal,Outline,new Rect(x-3.5,21,7,15),3.5,3.5);
            dc.DrawRoundedRectangle(Brushes.White,null,new Rect(x-1.6,23,3.2,1.5),.75,.75);
        }
        var glass=new LinearGradientBrush(Color.FromRgb(47,64,88),Color.FromRgb(13,19,34),90);
        dc.DrawRoundedRectangle(glass,Outline,new Rect(16,19.5,32,22),8,8);
        dc.DrawRoundedRectangle(Ink,null,new Rect(25,44,14,4),2,2);
        dc.DrawRoundedRectangle(Signal,null,new Rect(26.5,45,11,2),1,1);
    }

    private void DrawMicFace(DrawingContext dc)
    {
        if(!available) {
            DrawCrossEyes(dc,Colors.LightSteelBlue,28,7,2.3);
            FlatLine(dc,Colors.LightSteelBlue,36,3);
            return;
        }
        bool golden=emotion=="Golden";
        var coin=golden?GoldenEmotion.Sample(emotionProgress).Coin:default;
        bool blink=AnimationsEnabled && phase>.84 && phase<.97;
        for(int side=-1;side<=1;side+=2) {
            double x=32+side*7;
            double cx=x+(golden?Math.Clamp((coin.X-x)*.1,-2,2):lookX*1.7);
            double cy=28+(golden?Math.Clamp((coin.Y-28)*.14,-2,2):lookY*1.6);
            if(emotion is "Joy" or "Confetti") {
                var pen=muted?HappyMuted:HappyEyes;
                dc.DrawLine(pen,new Point(x-2.5,29),new Point(x,26));
                dc.DrawLine(pen,new Point(x,26),new Point(x+2.5,29));
            } else if(blink)
                dc.DrawRoundedRectangle(Signal,null,new Rect(x-2.6,27.5,5.2,1.4),.7,.7);
            else {
                dc.DrawEllipse(golden?Brushes.Gold:Signal,null,new Point(cx,cy),2.45,3.8);
                dc.DrawEllipse(Brushes.White,null,new Point(cx-.65,cy-1.7),.85,.95);
            }
            dc.DrawEllipse(Blush,null,new Point(32+side*11,33.4),2,1.1);
        }
        if(muted) {
            dc.DrawRoundedRectangle(Brushes.SlateGray,null,new Rect(25,34.8,14,1.3),.65,.65);
            DrawZipper(dc,26,38,35.4);
        }
        else if(talking)dc.DrawEllipse(Mint,null,new Point(32,35.5),3,1.5+Math.Abs(Math.Sin(phase*9))*1.8);
        else {
            dc.DrawLine(Smile,new Point(29,34.5),new Point(31,36.3));
            dc.DrawLine(Smile,new Point(31,36.3),new Point(33,36.3));
            dc.DrawLine(Smile,new Point(33,36.3),new Point(35,34.5));
        }
    }

    // ---------- Claude: глиняное существо ----------

    private void DrawClaude(DrawingContext dc)
    {
        var body = available ? Clay : Inactive;
        // Pixel silhouette from the reference: block body, side arms and four feet.
        dc.DrawRectangle(body,null,new Rect(8,12,48,32));
        double arm=wave>0?Math.Sin(wave*Math.PI*6)*5:0;
        dc.DrawRectangle(body,null,new Rect(0,28,10,8));
        if(emotion!="Golden")dc.DrawRectangle(body,null,new Rect(54,28-arm,10,8));
        double step=emotion=="Wander"?Math.Sin(phase*12)*2:0;
        for(int i=0;i<4;i++)dc.DrawRectangle(body,null,new Rect(12+i*12,42,5,10+(i%2==0?step:-step)));
        if(!available){DrawCrossEyes(dc,Colors.Black,25,12,2.5);return;}
        double open=AnimationsEnabled && phase>.84 && phase<.97?.2:1;
        bool happy=emotion is "Joy" or "Confetti";
        bool golden=emotion=="Golden";
        var coin=golden?GoldenEmotion.Sample(emotionProgress).Coin:default;
        for(double x=20;x<=44;x+=24) {
            if(happy){var pen=new Pen(Brushes.Black,2);dc.DrawLine(pen,new Point(x-2,25),new Point(x,23));dc.DrawLine(pen,new Point(x,23),new Point(x+2,25));}
            else {

                double gazeX=golden?Math.Clamp((coin.X-x)*.065,-1.8,1.8):lookX*1.3;
                double gazeY=golden?Math.Clamp((coin.Y-25)*.12,-2.5,1):lookY;
                dc.DrawRectangle(golden?Brushes.Gold:Brushes.Black,null,new Rect(x-2+gazeX,22+gazeY,4,7*open));
                if(golden)dc.DrawRectangle(Brushes.LemonChiffon,null,new Rect(x-1+gazeX,22+gazeY,1.2,2));
            }
        }
        if(muted){dc.DrawRectangle(Brushes.Black,null,new Rect(24,34,16,5));DrawZipper(dc,25,39,36.5);}
        else if(talking)dc.DrawRectangle(Brushes.Black,null,new Rect(27,34,10,3+Math.Abs(Math.Sin(phase*12))*5));
        else {dc.DrawRectangle(Brushes.Black,null,new Rect(27,35,10,2));dc.DrawRectangle(Brushes.Black,null,new Rect(25,33,2,2));dc.DrawRectangle(Brushes.Black,null,new Rect(37,33,2,2));}
    }

    private void DrawEmotion(DrawingContext dc)
    {
        if(emotion=="Confetti") {
            Brush[] colors={Brushes.Coral,Brushes.Gold,Brushes.MediumTurquoise,Brushes.Orchid};
            for(int i=0;i<16;i++) {
                double t=(emotionProgress+i*.073)%1;
                dc.DrawRectangle(colors[i%4],null,new Rect(5+(i*17)%55,2+t*48,2,3));
            }
        }
        if(emotion=="Golden") {
            var pose=GoldenEmotion.Sample(emotionProgress);
            var skin=new SolidColorBrush(kind=="Claude"?Color.FromRgb(216,119,87):Color.FromRgb(247,249,255));
            var outline=new Pen(new SolidColorBrush(kind=="Claude"?Color.FromRgb(169,81,55):Color.FromRgb(26,35,54)),.65);
            // The arm replaces the normal right arm, with an open palm under the coin.
            var armPen=new Pen(skin,5) {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawLine(armPen,new Point(kind=="Claude"?53:49,32),new Point(52,pose.Palm.Y+3));
            dc.DrawLine(armPen,new Point(52,pose.Palm.Y+3),pose.Palm);
            dc.DrawRoundedRectangle(skin,outline,new Rect(pose.Palm.X-5,pose.Palm.Y-.5,10,4),1.8,1.8);
            // Bevel, inset rim and stamped star remain legible at the pet's actual size.
            double rx=4.2*Math.Max(.20,Math.Abs(Math.Cos(pose.Spin)));
            var metal=new LinearGradientBrush();
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(255,245,173),0));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(255,204,66),.42));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(190,117,16),1));
            dc.DrawEllipse(metal,new Pen(Brushes.DarkGoldenrod,.8),pose.Coin,rx,4.5);
            dc.DrawEllipse(null,new Pen(Brushes.LemonChiffon,.55),pose.Coin,rx*.73,3.35);
            if(rx>2) {
                var star=new StreamGeometry();
                using(var ctx=star.Open()) {
                    for(int i=0;i<8;i++) {
                        double a=i*Math.PI/4-Math.PI/2,r=i%2==0?2.1:.8;
                        var p=new Point(pose.Coin.X+Math.Cos(a)*r*rx/4.2,pose.Coin.Y+Math.Sin(a)*r);
                        if(i==0)ctx.BeginFigure(p,true,true);else ctx.LineTo(p,true,false);
                    }
                }
                dc.DrawGeometry(Brushes.LemonChiffon,null,star);
            }
            // Fingers overlap the lower coin only on contact, never while it is in flight.
            if(pose.Grip>0) {
                dc.DrawRoundedRectangle(skin,outline,new Rect(pose.Palm.X-4,pose.Palm.Y-1.5*pose.Grip,8,3),1.2,1.2);
                dc.DrawLine(new Pen(outline.Brush,.6),new Point(55,pose.Palm.Y),new Point(55,pose.Palm.Y+1.5));
            }
            if(pose.Sparkle>0)for(int i=0;i<4;i++) {
                double a=i*Math.PI/2+.4;
                var p=pose.Coin+new Vector(Math.Cos(a)*8,Math.Sin(a)*8);
                double r=pose.Sparkle*1.5;var shine=new Pen(Brushes.LemonChiffon,.8);
                dc.DrawLine(shine,p-new Vector(r,0),p+new Vector(r,0));
                dc.DrawLine(shine,p-new Vector(0,r),p+new Vector(0,r));
            }
        }
    }

    private void DrawKeyboard(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(49,57,72)),new Pen(Brushes.SlateGray,1),new Rect(11,45,42,13),3,3);
        for(int row=0;row<2;row++)for(int col=0;col<9;col++)
            dc.DrawRoundedRectangle(Brushes.LightSteelBlue,null,new Rect(15+col*4,48+row*4,2.6,2.4),.5,.5);
        var hands=new SolidColorBrush(kind=="Claude"?Color.FromRgb(231,143,104):Color.FromRgb(241,244,249));
        double tap=Math.Sin(phase*24);
        dc.DrawRoundedRectangle(hands,null,new Rect(19,41+tap*1.7,9,6),2,2);
        dc.DrawRoundedRectangle(hands,null,new Rect(36,41-tap*1.7,9,6),2,2);
    }

    private static void DrawZipper(DrawingContext dc, double x0, double x1, double y)
    {
        var dark = new Pen(new SolidColorBrush(Color.FromRgb(108, 114, 122)), 0.9);
        var light = new Pen(new SolidColorBrush(Color.FromRgb(228, 233, 239)), 1.0)
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        int teeth = Math.Max(4, (int)Math.Round((x1 - x0) / 1.9));
        double step = (x1 - x0) / teeth;
        for (int i = 0; i < teeth; i++)
        {
            double x = x0 + (i + 0.5) * step;
            double dir = i % 2 == 0 ? -1 : 1;
            dc.DrawLine(light, new Point(x, y), new Point(x + step * 0.3 * dir, y + dir * 1.1));
            dc.DrawLine(dark, new Point(x, y), new Point(x, y + dir * 0.45));
        }

        // Бегунок и язычок, как на молнии рюкзака.
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(196, 203, 211)),
            new Pen(new SolidColorBrush(Color.FromRgb(96, 102, 110)), 0.8), new Rect(x1 - 1.1, y - 2.5, 3.2, 5), 1.2, 1.2);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(150, 157, 165)), null, new Rect(x1 - 0.1, y + 2.1, 1.6, 3.2), 0.7, 0.7);
    }

    private static void DrawCrossEyes(DrawingContext dc, Color color, double y, double spread, double size)
    {
        var pen = new Pen(new SolidColorBrush(color), 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        foreach (double cx in new[] { 32 - spread, 32 + spread })
        {
            dc.DrawLine(pen, new Point(cx - size, y - size), new Point(cx + size, y + size));
            dc.DrawLine(pen, new Point(cx + size, y - size), new Point(cx - size, y + size));
        }
    }

    private static void FlatLine(DrawingContext dc, Color color, double y, double halfWidth)
    {
        var pen = new Pen(new SolidColorBrush(color), 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pen, new Point(32 - halfWidth, y), new Point(32 + halfWidth, y));
    }

    private static SolidColorBrush Solid(byte r,byte g,byte b)
    {
        var brush=new SolidColorBrush(Color.FromRgb(r,g,b));
        brush.Freeze();
        return brush;
    }
    private static readonly Brush Clay=Solid(216,119,87), Inactive=Solid(154,154,154);
    private static readonly Brush Shadow = CreateShadow();
    private static Brush CreateShadow()
    {
        var brush = new RadialGradientBrush(Color.FromArgb(90, 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

}
