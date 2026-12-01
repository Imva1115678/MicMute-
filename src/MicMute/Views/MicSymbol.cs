using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
namespace MicMute.Views;
public sealed class MicSymbol : Viewbox
{
    private readonly System.Windows.Shapes.Path body;
    private readonly Line slash;
    public MicSymbol()
    {
        var canvas = new Canvas { Width=64,Height=64 };
        body = new System.Windows.Shapes.Path { Data=Geometry.Parse("M25,12 A7,7 0 0 1 39,12 L39,30 A7,7 0 0 1 25,30 Z M19,27 L19,30 A13,13 0 0 0 45,30 L45,27 M32,43 L32,53 M24,53 L40,53"), StrokeThickness=3.5, StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round };
        slash = new Line { X1=12,Y1=10,X2=52,Y2=53,StrokeThickness=4,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round };
        canvas.Children.Add(body); canvas.Children.Add(slash); Child=canvas; Set(false,true);
    }
    public void Set(bool muted,bool available)
    {
        var brush = !available ? Brushes.Gray : muted ? new SolidColorBrush(Color.FromRgb(255,82,95)) : Brushes.White;
        body.Stroke=brush; slash.Stroke=brush; slash.Visibility=muted ? Visibility.Visible : Visibility.Collapsed;
    }
}
