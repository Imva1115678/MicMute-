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
    public static readonly string[] Themes = { "Black", "Dark", "White", "Green", "Red", "Glass", "Custom" };
    public static void Apply(AppSettings s, Window window)
    {
        string bg = "#101112", panel = "#1D1F21", text = "#F4F5F6", muted = "#A8AFB5";
        switch(s.Theme) {
            case "Dark": bg="#20242B"; panel="#2B3039"; break;
            case "White": bg="#F6F7F9"; panel="#FFFFFF"; text="#182029"; muted="#58616C"; break;
            case "Green": bg="#0C1915"; panel="#142B22"; break;
            case "Red": bg="#1D1015"; panel="#321C24"; break;
            case "Glass": bg="#70101820"; panel="#993C4653"; break;
            case "Custom": bg=ValidColor(s.CustomBackground,"#141820"); panel=ValidColor(s.CustomPanel,"#242C38"); text=ValidColor(s.CustomText,"#F4F5F6"); muted=text; break;
        }
        var resources = System.Windows.Application.Current.Resources;
        void Set(string key,string color)
        {
            var value=(Color)ColorConverter.ConvertFromString(color);
            if(resources[key] is SolidColorBrush old && old.Color==value)return;
            var brush=new SolidColorBrush(value);
            brush.Freeze();
            resources[key]=brush;
        }
        Set("WindowBrush",bg); Set("PanelBrush",panel); Set("TextBrush",text); Set("MutedBrush",muted);
        // Dropdowns are separate popup windows without system blur: in Glass a translucent list shows the page through it.
        Set("PopupBrush",s.Theme == "Glass" ? "#FF1F262F" : panel);
        Set("AccentBrush",ValidColor(s.Accent,"#45D99A")); Set("DangerBrush","#FF525F");
        Set("InputBrush",s.Theme == "White" ? "#E7EBEF" : s.Theme == "Glass" ? "#40515E70" : "#30353B");
        window.Opacity = s.Opacity;
        int backdrop = s.Theme == "Glass" ? 3 : 1, dark = s.Theme == "White" ? 0 : 1, round = 2;
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        DwmSetWindowAttribute(hwnd, 38, ref backdrop, sizeof(int)); DwmSetWindowAttribute(hwnd,20,ref dark,sizeof(int));
        // Apply rounding after WindowChrome has configured the final non-client frame.
        // Стеклянной рамкой владеет WindowChrome: DWM тогда рисует скругление и тень.
        // В остальных темах рамка 1 px включает этот режим, не размывая содержимое.
        if (System.Windows.Shell.WindowChrome.GetWindowChrome(window) is { } chrome)
            chrome.GlassFrameThickness = s.Theme == "Glass" ? new Thickness(-1) : new Thickness(0, 0, 0, 1);
        int result=DwmSetWindowAttribute(hwnd,33,ref round,sizeof(int));
        if(result!=0)System.Diagnostics.Debug.WriteLine($"Window rounding unavailable: 0x{result:X8}");
    }
    public static string ValidColor(string? value,string fallback) { try { return ((Color)ColorConverter.ConvertFromString(value ?? "")).ToString(); } catch { return fallback; } }
    [StructLayout(LayoutKind.Sequential)] private struct Margins { public int Left,Right,Top,Bottom; }
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
}
