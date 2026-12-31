using System;
using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media;

namespace MicMute.Services;

public static class OptimizationService
{
    private static readonly ConcurrentDictionary<string, SolidColorBrush> brushCache = new();
    private static readonly ConcurrentDictionary<string, FontFamily> fontCache = new();

    public static SolidColorBrush GetCachedBrush(string colorHex)
    {
        return brushCache.GetOrAdd(colorHex, hex =>
        {
            try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
            catch { return new SolidColorBrush(Colors.White); }
        });
    }

    public static FontFamily GetCachedFont(string fontName)
    {
        return fontCache.GetOrAdd(fontName, name => new FontFamily(name));
    }

    public static void ClearCache()
    {
        brushCache.Clear();
        fontCache.Clear();
    }

    public static void EnableWpfOptimizations()
    {
        try
        {
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default;
            RenderOptions.SetBitmapScalingMode(null, BitmapScalingMode.LowQuality);
            RenderOptions.SetEdgeMode(null, EdgeMode.Aliased);
        }
        catch { }
    }

    public static void ConfigureDispatcher()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null)
        {
            dispatcher.UnhandledException += (s, e) =>
            {
                System.Diagnostics.Debug.WriteLine($"Dispatcher unhandled: {e.Exception}");
                e.Handled = true;
            };
        }
    }
}