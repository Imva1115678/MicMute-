using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MicMute.Services;
using MicMute.ViewModels;
namespace MicMute.Views;
public sealed partial class MainWindow : Window
{
    private readonly MainViewModel vm;
    private readonly StackPanel content=new();
    private readonly TextBlock error=new();
    private readonly TextBlock hotkeyLabel=new();
    private readonly MicSymbol symbol=new() { Width=82,Height=82 };
    private readonly ProgressBar meter=new() { Minimum=0,Maximum=100,Height=6,Margin=new Thickness(0,12,0,8) };
    private readonly TextBlock level=new();
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(80) };
    private readonly System.Collections.Generic.List<Action> disposals=new();
    private readonly System.Collections.Generic.List<Button> navigation=new();
    private int page;
    public event Action? PreferencesChanged;
    public event Action? PreviewOverlayRequested;
    public event Action? ExitRequested;
    public event Action? HiddenToBackground;
    public bool AllowClose { get; set; }
    public HotkeyService? Hotkeys { get; set; }
    public MainWindow(MainViewModel vm)
    {
        this.vm=vm; DataContext=vm;
        Title="MicMute"; Width=1020; Height=820; MinWidth=840; MinHeight=620;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/MicMute;component/Assets/MicMute.ico"));
        SetResourceReference(BackgroundProperty,"WindowBrush"); SetResourceReference(ForegroundProperty,"TextBrush");
        FontFamily=new FontFamily("Segoe UI Variable Text");
        var root=new Grid(); root.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(212) }); root.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar=new StackPanel { Margin=new Thickness(24,28,16,24) };
        sidebar.Children.Add(new TextBlock { Text="MicMute",FontSize=28,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4,0,0,6) });
        sidebar.Children.Add(Muted("Ваш голос. Ваш контроль.",new Thickness(4,0,0,32)));
        string[] names={"Микрофон","Оформление","Звуки","Горячая клавиша","Оверлей и виджет","Уведомления","Общие"};
        string[] icons={"\uE720","\uE790","\uE767","\uE765","\uE7F4","\uE7ED","\uE713"};
        for(int i=0;i<names.Length;i++) {
            int index=i; var row=new StackPanel { Orientation=Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text=icons[i],FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=18,Width=30,VerticalAlignment=VerticalAlignment.Center });
            row.Children.Add(new TextBlock {Text=names[i],FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap});
            var b=Button(row,()=>ShowPage(index)); b.Padding=new Thickness(12,12,6,12); b.HorizontalContentAlignment=HorizontalAlignment.Left;
            navigation.Add(b); sidebar.Children.Add(b);
        }
        sidebar.Children.Add(Muted("Windows Core Audio\nВерсия "+(typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"),new Thickness(4,36,0,0)));
        root.Children.Add(sidebar);
        var right=new Grid { Margin=new Thickness(24,28,32,24) }; right.RowDefinitions.Add(new RowDefinition()); right.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var scroll=new ScrollViewer { Content=content }; right.Children.Add(scroll);
        error.SetResourceReference(TextBlock.ForegroundProperty,"DangerBrush"); error.Margin=new Thickness(0,12,0,0); Grid.SetRow(error,1); right.Children.Add(error); Grid.SetColumn(right,1); root.Children.Add(right); Content=root;
        vm.Changed+=UpdateState;

        Closing+=(_,e)=> { if(AllowClose) return; if(vm.Settings.CloseBehavior=="Exit") { e.Cancel=true; ExitRequested?.Invoke(); return; } e.Cancel=true; Hide(); HiddenToBackground?.Invoke(); };
        StateChanged+=(_,_)=> { if(WindowState==WindowState.Minimized && vm.Settings.MinimizeToTray) Hide(); };
        ShowPage(0);
    }
    public void OpenSettings() { ShowPage(1); Show(); WindowState=WindowState.Normal; Activate(); }
    public void ApplyPreferences()
    {
        ThemeService.Apply(vm.Settings,this); content.LayoutTransform=new ScaleTransform(vm.Settings.UiScale,vm.Settings.UiScale);
        PreferencesChanged?.Invoke(); UpdateState();
    }
    private void Commit(bool rebuild=false)
    {
        vm.Save(); vm.Sounds.Play("settings",vm.Settings); ApplyPreferences(); if(rebuild) ShowPage(page);
    }
    public void ApplyScale() { content.LayoutTransform=new ScaleTransform(vm.Settings.UiScale,vm.Settings.UiScale); }
    public void UpdateMeter() { meter.Value=vm.Audio.Available ? vm.Audio.Peak*100 : 0; level.Text=vm.Audio.Available ? $"Уровень входа · {vm.Audio.Peak*100:0}%" : "Устройство недоступно"; }
    public void UpdateState()
    {
        UpdateMeter();
        symbol.Set(vm.Audio.Muted,vm.Audio.Available);
        if(symbol.Parent is Button micButton) {
            micButton.IsEnabled=vm.Audio.Available;
            micButton.BorderThickness=new Thickness(1);
            micButton.SetResourceReference(System.Windows.Controls.Button.BorderBrushProperty,vm.Audio.Muted ? "DangerBrush" : "AccentBrush");
            micButton.ToolTip=vm.Audio.Available ? "Переключить выбранный микрофон · "+HotkeyText() : vm.Audio.Error;
        }
        error.Text=string.Join("\n",new[]{vm.Error,vm.Audio.Error,Hotkeys?.Error??"",vm.Sounds.Error}.Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct());
        hotkeyLabel.Text=vm.Settings.HotkeyEnabled ? HotkeyText() : "Горячая клавиша отключена";
    }
    public string HotkeyText()
    {
        uint m=vm.Settings.HotkeyModifiers;
        return ((m&2)!=0 ? "Ctrl + " : "")+((m&4)!=0 ? "Shift + " : "")+((m&1)!=0 ? "Alt + " : "")+((m&8)!=0 ? "Win + " : "")+KeyInterop.KeyFromVirtualKey((int)vm.Settings.HotkeyKey);
    }
    public void ShowPage(int index)
    {
        foreach(var dispose in disposals) dispose(); disposals.Clear();
        if(symbol.Parent is ContentControl oldButton) oldButton.Content=null;
        foreach(var reusable in new FrameworkElement[]{meter,level,hotkeyLabel}) if(reusable.Parent is Panel oldPanel) oldPanel.Children.Remove(reusable);
        page=index; content.Children.Clear();
        switch(index) { case 0: Home(); break; case 1: Appearance(); break; case 2: Sounds(); break; case 3: HotkeySettings(); break; case 4: Visuals(); break; case 5: Notifications(); break; default: General(); break; }
        foreach(var b in navigation) b.SetResourceReference(System.Windows.Controls.Button.BackgroundProperty,navigation.IndexOf(b)==index ? "InputBrush" : "WindowBrush");
        UpdateState();
        content.BeginAnimation(OpacityProperty,null); content.RenderTransform=new TranslateTransform();
        if(vm.Settings.Animations) {
            var ease=new CubicEase { EasingMode=EasingMode.EaseOut };
            content.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));
            ((TranslateTransform)content.RenderTransform).BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(220)) { EasingFunction=ease });
        }
    }
    private void Home()
    {
        Heading("Микрофон","Управляйте именно тем устройством, которое используете в игре или звонке.");
        var hero=new StackPanel { HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,12) };
        var toggle=Button(symbol,()=> { vm.Toggle(); if(vm.Settings.Animations) { var scale=new ScaleTransform(1,1); symbol.RenderTransformOrigin=new Point(.5,.5); symbol.RenderTransform=scale; var a=new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(220)) { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop }; scale.BeginAnimation(ScaleTransform.ScaleXProperty,a); scale.BeginAnimation(ScaleTransform.ScaleYProperty,a); } });
        toggle.Width=144; toggle.Height=128; toggle.SetResourceReference(System.Windows.Controls.Button.BackgroundProperty,"PanelBrush"); hero.Children.Add(toggle);
        var status=new TextBlock { FontSize=24,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,12,0,4) }; status.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.Status))); hero.Children.Add(status);
        var detail=Muted("",new Thickness(0,0,0,12)); detail.TextAlignment=TextAlignment.Center; detail.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.StatusDetail))); hero.Children.Add(detail);
        hotkeyLabel.TextAlignment=TextAlignment.Center; hotkeyLabel.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush"); hero.Children.Add(hotkeyLabel); content.Children.Add(hero);
        var card=Card("Источник звука");
        card.Children.Add(Muted("Выберите микрофон, которым будет управлять MicMute",new Thickness(0,0,0,4)));
        var deviceRow=new FrameworkElementFactory(typeof(StackPanel));deviceRow.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        var deviceIcon=new FrameworkElementFactory(typeof(TextBlock));deviceIcon.SetValue(TextBlock.TextProperty,"\uE720");deviceIcon.SetValue(TextBlock.FontFamilyProperty,new FontFamily("Segoe Fluent Icons"));deviceIcon.SetValue(TextBlock.FontSizeProperty,19.0);deviceIcon.SetValue(TextBlock.MarginProperty,new Thickness(0,0,12,0));deviceIcon.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);deviceIcon.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");deviceRow.AppendChild(deviceIcon);
        var deviceText=new FrameworkElementFactory(typeof(TextBlock)); deviceText.SetBinding(TextBlock.TextProperty,new Binding("Name")); deviceText.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush"); deviceText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis); deviceText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);deviceText.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);deviceRow.AppendChild(deviceText);
        var devices=new ComboBox { ItemTemplate=new DataTemplate { VisualTree=deviceRow },SelectedValuePath="Id",MinHeight=58,ToolTip="Выберите устройство. Список обновляется при открытии." };
        bool filling=false;
        void Populate() { filling=true; devices.ItemsSource=vm.Audio.Devices; devices.SelectedValue=vm.Audio.SelectedId; filling=false; }
        Populate();
        void SyncDevices() { if(!ReferenceEquals(devices.ItemsSource,vm.Audio.Devices)) Populate(); }
        vm.Audio.StateChanged+=SyncDevices; disposals.Add(()=>vm.Audio.StateChanged-=SyncDevices);
        devices.DropDownOpened+=(_,_)=> { vm.Audio.Refresh(vm.Settings.DeviceId); Populate(); };
        devices.SelectionChanged+=(_,_)=> { if(!filling && devices.SelectedValue is string id) vm.Select(id); };
        var pickerRow=new Grid();pickerRow.ColumnDefinitions.Add(new ColumnDefinition());pickerRow.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
        pickerRow.Children.Add(devices);
        var refresh=Button(new TextBlock {Text="\uE72C",FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=18},()=>{ vm.Audio.Refresh(vm.Settings.DeviceId); Populate(); });refresh.Width=52;refresh.Height=58;refresh.Margin=new Thickness(10,8,0,16);refresh.ToolTip="Обновить список микрофонов";System.Windows.Automation.AutomationProperties.SetName(refresh,"Обновить список микрофонов");Grid.SetColumn(refresh,1);pickerRow.Children.Add(refresh);card.Children.Add(pickerRow);
        card.Children.Add(meter); card.Children.Add(level);
        card.Children.Add(Muted("Скажите несколько слов, чтобы проверить уровень. При выключенном микрофоне он может быть нулевым.",new Thickness(0,8,0,0)));
        Check(card,"Синхронизировать состояние в фоне",vm.Settings.AutoSync,v=>vm.Settings.AutoSync=v);
        card.Children.Add(Muted("В Discord, Zoom и игре выберите этот же микрофон. MicMute не отключает другие устройства.",new Thickness(0,8,0,0)));
    }
    private void Heading(string title,string subtitle)
    {
        content.Children.Add(new TextBlock { Text=title,FontSize=28,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8) });
        content.Children.Add(Muted(subtitle,new Thickness(0,0,0,20)));
    }
    private StackPanel Card(string title)
    {
        var panel=new StackPanel(); panel.Children.Add(new TextBlock { Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,12) });
        var border=new Border { CornerRadius=new CornerRadius(18),Padding=new Thickness(22),Margin=new Thickness(0,0,0,16),Child=panel,BorderThickness=new Thickness(1) }; border.SetResourceReference(Border.BackgroundProperty,"PanelBrush");border.SetResourceReference(Border.BorderBrushProperty,"InputBrush"); content.Children.Add(border); return panel;
    }
    private static TextBlock Muted(string text,Thickness margin) { var t=new TextBlock { Text=text,Margin=margin,FontSize=13,LineHeight=20,TextWrapping=TextWrapping.Wrap }; t.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); return t; }
    private static Button Button(object label,Action action) { var b=new Button { Content=label }; b.Click+=(_,_)=>action(); return b; }
    private void Check(StackPanel parent,string label,bool value,Action<bool> setter)
    {
        var c=new CheckBox { Content=label,IsChecked=value }; c.Click+=(_,_)=>{setter(c.IsChecked==true);Commit();}; parent.Children.Add(c);
    }
    private void Choice(StackPanel parent,string label,string[] values,string current,Action<string> setter)
    {
        parent.Children.Add(new TextBlock { Text=label }); var combo=new ComboBox { ItemsSource=values,SelectedItem=current };
        combo.SelectionChanged+=(_,_)=> { if(combo.SelectedItem is string s) { setter(s); Commit(); } }; parent.Children.Add(combo);
    }
    private void Range(StackPanel parent,string label,double min,double max,double current,Action<double> setter,string format="0.00")
    {
        var text=new TextBlock { Text=label+" · "+current.ToString(format) }; parent.Children.Add(text);
        var slider=new Slider { Minimum=min,Maximum=max,Value=current,TickFrequency=(max-min)/20,IsSnapToTickEnabled=true };
        slider.ValueChanged+=(_,_)=>{ setter(slider.Value); text.Text=label+" · "+slider.Value.ToString(format); };
        slider.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,new System.Windows.Controls.Primitives.DragCompletedEventHandler((_,_)=>Commit()));
        slider.PreviewMouseLeftButtonUp+=(_,_)=>Commit(); slider.PreviewKeyUp+=(_,_)=>Commit(); parent.Children.Add(slider);
    }
    public void ShutdownView() { timer.Stop(); vm.Changed-=UpdateState; foreach(var dispose in disposals) dispose(); }
}
