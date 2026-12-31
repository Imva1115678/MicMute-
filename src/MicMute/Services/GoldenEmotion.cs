using System;
using System.Windows;

namespace MicMute.Services;

// One pose drives the hand, coin and gaze; the contact point cannot drift.
public readonly record struct GoldenPose(Point Palm, Point Coin, double Spin, double Grip, double Sparkle);
public static class GoldenEmotion
{
    public const double Release = .20, Catch = .72;
    private static double Ease(double t) { t=Math.Clamp(t,0,1); return t*t*(3-2*t); }
    public static GoldenPose Sample(double progress)
    {
        double t=Math.Clamp(progress,0,1);
        double palmY;
        if(t<.12) palmY=34+3*Ease(t/.12); // wind up
        else if(t<Release) palmY=37-10*Ease((t-.12)/(Release-.12));
        else if(t<Catch) palmY=27+3*Ease((t-Release)/(Catch-Release));
        else if(t<.80) palmY=30+4*Ease((t-Catch)/.08); // absorb the catch
        else palmY=34-2*Ease((t-.80)/.20);
        var palm=new Point(56,palmY);
        double flight=Math.Clamp((t-Release)/(Catch-Release),0,1);
        bool airborne=t>Release && t<Catch;
        var coin=airborne
            ? new Point(56-5*Math.Sin(Math.PI*flight),22+3*flight-17*4*flight*(1-flight))
            : new Point(palm.X,palm.Y-5);
        double grip=t<Release ? 1-Ease((t-.12)/.08) : t<Catch ? 0 : Ease((t-Catch)/.08);
        return new GoldenPose(palm,coin,airborne?flight*6*Math.PI:0,grip,
            t>Catch?Math.Sin(Math.Clamp((t-Catch)/.28,0,1)*Math.PI):0);
    }
}
