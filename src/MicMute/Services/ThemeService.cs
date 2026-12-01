using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MicMute.Models;
namespace MicMute.Services;
public static class ThemeService
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    public static readonly string[] Themes = { "Black", "Dark", "White", "Green", "Red", "Glass" };
    public static void Apply(AppSettings s, Window window)
    {
        string bg = "#101112", panel = "#1D1F21", text = "#F4F5F6", muted = "#A8AFB5";
        switch(s.Theme) {
            case "Dark": bg="#20242B"; panel="#2B3039"; break;
            case "White": bg="#F6F7F9"; panel="#FFFFFF"; text="#182029"; muted="#58616C"; break;
            case "Green": bg="#0C1915"; panel="#142B22"; break;
            case "Red": bg="#1D1015"; panel="#321C24"; break;
            case "Glass": bg="#70101820"; panel="#553C4653"; break;
        }
        var resources = System.Windows.Application.Current.Resources;
        void Set(string key,string color) => resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        Set("WindowBrush",bg); Set("PanelBrush",panel); Set("TextBrush",text); Set("MutedBrush",muted);
        Set("AccentBrush",s.Accent); Set("DangerBrush","#FF525F");
        Set("InputBrush",s.Theme == "White" ? "#E7EBEF" : s.Theme == "Glass" ? "#40515E70" : "#30353B");
        window.Opacity = s.Opacity;
        int backdrop = s.Theme == "Glass" ? 3 : 1, dark = s.Theme == "White" ? 0 : 1;
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        DwmSetWindowAttribute(hwnd, 38, ref backdrop, sizeof(int)); DwmSetWindowAttribute(hwnd,20,ref dark,sizeof(int));
        if (s.Theme == "Glass") {
            var source = HwndSource.FromHwnd(hwnd); if(source?.CompositionTarget != null) source.CompositionTarget.BackgroundColor = Colors.Transparent;
            var margins = new Margins { Left=-1,Right=-1,Top=-1,Bottom=-1 }; DwmExtendFrameIntoClientArea(hwnd, ref margins);
        } else { var margins = new Margins(); DwmExtendFrameIntoClientArea(hwnd, ref margins); }
    }
    [StructLayout(LayoutKind.Sequential)] private struct Margins { public int Left,Right,Top,Bottom; }
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
}
