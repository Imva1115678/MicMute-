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
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(120) };
    private readonly System.Collections.Generic.List<Action> disposals=new();
    private readonly System.Collections.Generic.List<Button> navigation=new();
    private readonly ScrollViewer scroll=new();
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
        // Своя строка заголовка: системная рамка убрана, остаются только кнопки MicMute.
        System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome { CaptionHeight=40,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0,0,0,1),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false });
        // Без WS_CAPTION DWM не рисует системные кнопки заголовка поверх наших.
        SourceInitialized+=(_,_)=> { var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle; SetWindowLong(hwnd,-16,GetWindowLong(hwnd,-16)&~0x00C00000); };
        var titleBar = new Grid { Height = 40, Background = Brushes.Transparent };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition());
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Контейнер для кнопок управления окном
        var windowControls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 8, 0)
        };

        // Кнопки управления окном
        var minimizeBtn = CreateWindowControlButton("\uE921", "Свернуть");
        var maximizeBtn = CreateWindowControlButton("\uE922", "Развернуть");
        var closeBtn = CreateWindowControlButton("\uE8BB", "Закрыть", true);

        minimizeBtn.Click += (s, e) => WindowState = WindowState.Minimized;
        maximizeBtn.Click += (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        closeBtn.Click += (s, e) => Close();

        windowControls.Children.Add(minimizeBtn);
        windowControls.Children.Add(maximizeBtn);
        windowControls.Children.Add(closeBtn);

        Grid.SetColumn(windowControls, 1);
        titleBar.Children.Add(windowControls);

        // Основной контейнер
        var root=new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());

        root.Children.Add(titleBar);

        var contentGrid = new Grid();
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(212) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetRow(contentGrid, 1);
        root.Children.Add(contentGrid);

        var sidebar=new StackPanel { Margin=new Thickness(24,4,16,24) };
        sidebar.Children.Add(new TextBlock { Text="MicMute",FontSize=28,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4,0,0,6) });
        sidebar.Children.Add(Muted("Ваш голос. Ваш контроль.",new Thickness(4,0,0,32)));
        string[] names={"Микрофон","Оформление","Звуки","Горячая клавиша","Оверлей и виджет","Уведомления","Общие","Питомцы"};
        string[] icons={"\uE720","\uE790","\uE767","\uE765","\uE7F4","\uE7ED","\uE713","\uE734"};
        for(int i=0;i<names.Length;i++) {
            int index=i; var row=new StackPanel { Orientation=Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text=icons[i],FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=18,Width=30,VerticalAlignment=VerticalAlignment.Center });
            row.Children.Add(new TextBlock {Text=names[i],FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap});
            var b=Button(row,()=> { if(page!=index)ShowPage(index); }); b.Padding=new Thickness(12,12,6,12); b.HorizontalContentAlignment=HorizontalAlignment.Left;
            navigation.Add(b); sidebar.Children.Add(b);
        }
        sidebar.Children.Add(Muted("Windows Core Audio\nВерсия "+(typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"),new Thickness(4,36,0,0)));
        contentGrid.Children.Add(sidebar);
        var right=new Grid { Margin=new Thickness(24,4,32,24) }; right.RowDefinitions.Add(new RowDefinition()); right.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        scroll.Content=content; right.Children.Add(scroll);
        error.SetResourceReference(TextBlock.ForegroundProperty,"DangerBrush"); error.Margin=new Thickness(0,12,0,0); Grid.SetRow(error,1); right.Children.Add(error); Grid.SetColumn(right,1); contentGrid.Children.Add(right); Content=root;
        vm.Changed+=UpdateState;

        Closing+=(_,e)=> { if(AllowClose) return; if(vm.Settings.CloseBehavior=="Exit") { e.Cancel=true; ExitRequested?.Invoke(); return; } e.Cancel=true; Hide(); HiddenToBackground?.Invoke(); };
        StateChanged+=(_,_)=> { if(WindowState==WindowState.Minimized && vm.Settings.MinimizeToTray) Hide(); };
        StateChanged+=(_,_)=> {
            bool maximized=WindowState==WindowState.Maximized;
            ((TextBlock)maximizeBtn.Content).Text=maximized ? "\uE923" : "\uE922"; maximizeBtn.ToolTip=maximized ? "Восстановить" : "Развернуть";
            System.Windows.Automation.AutomationProperties.SetName(maximizeBtn,maximized?"Восстановить":"Развернуть");
            // Без системной рамки развёрнутое окно выходит за край экрана на толщину рамки.
            root.Margin=maximized ? new Thickness(8) : new Thickness(0);
        };
        ShowPage(0);
    }
    public void OpenSettings() { ShowPage(1); Show(); WindowState=WindowState.Normal; Activate(); }
    public void ApplyPreferences()
    {
        if(PreferencesChanged!=null)PreferencesChanged();
        else { ThemeService.Apply(vm.Settings,this); ApplyScale(); UpdateState(); }
    }
    private void Commit(bool rebuild=false)
    {
        vm.Save(); if(!vm.Confirmations.IsPlaying)vm.Sounds.Play("settings",vm.Settings); ApplyPreferences(); if(rebuild) ShowPage(page);
    }
    public void ApplyScale()
    {
        if(content.LayoutTransform is ScaleTransform scale && scale.ScaleX==vm.Settings.UiScale)return;
        content.LayoutTransform=new ScaleTransform(vm.Settings.UiScale,vm.Settings.UiScale);
    }
    public bool MeterVisible=>page==0 && IsVisible && WindowState!=WindowState.Minimized;
    private int displayedLevel=-2;
    public void UpdateMeter()
    {
        if(!MeterVisible)return;
        int value=vm.Audio.Available ? (int)Math.Round(vm.Audio.Peak*100) : -1;
        if(value==displayedLevel)return;
        displayedLevel=value;
        meter.Value=Math.Max(0,value);
        level.Text=value>=0 ? $"Уровень входа · {value}%" : "Устройство недоступно";
    }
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
        error.Text=string.Join("\n",new[]{vm.Error,vm.Audio.Error,Hotkeys?.Error??"",vm.Sounds.Error,vm.Confirmations.Error}.Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct());
        hotkeyLabel.Text=vm.Settings.HotkeyEnabled ? HotkeyText() : "Отключена";
    }
    public string HotkeyText()
    {
        uint m=vm.Settings.HotkeyModifiers;
        return ((m&2)!=0 ? "Ctrl + " : "")+((m&4)!=0 ? "Shift + " : "")+((m&1)!=0 ? "Alt + " : "")+((m&8)!=0 ? "Win + " : "")+KeyInterop.KeyFromVirtualKey((int)vm.Settings.HotkeyKey);
    }
    public void ShowPage(int index)
    {
        foreach(var dispose in disposals) dispose(); disposals.Clear();
        if(hotkeyLabel.Parent is ContentControl oldKey)oldKey.Content=null;
        if(symbol.Parent is ContentControl oldButton) oldButton.Content=null;
        foreach(var reusable in new FrameworkElement[]{meter,level,hotkeyLabel}) if(reusable.Parent is Panel oldPanel) oldPanel.Children.Remove(reusable);
        bool navigating=page!=index;
        if(navigating)scroll.ScrollToTop();
        page=index; content.Children.Clear();
        switch(index) { case 0: Home(); break; case 1: Appearance(); break; case 2: Sounds(); break; case 3: HotkeySettings(); break; case 4: Visuals(); break; case 5: Notifications(); break; case 7: Mascots(); break; default: General(); break; }
        for(int i=0;i<navigation.Count;i++) {
            var b=navigation[i];
            b.SetResourceReference(Control.BackgroundProperty,i==index?"InputBrush":"WindowBrush");
            b.SetResourceReference(Control.BorderBrushProperty,i==index?"AccentBrush":"WindowBrush");
            b.BorderThickness=new Thickness(3,0,0,0);
            b.FontWeight=i==index?FontWeights.SemiBold:FontWeights.Normal;
        }
        UpdateState();
        content.BeginAnimation(OpacityProperty,null); content.RenderTransform=new TranslateTransform();
        if(navigating && vm.Settings.Animations) {
            var ease=new CubicEase { EasingMode=EasingMode.EaseOut };
            content.BeginAnimation(OpacityProperty,new DoubleAnimation(.8,1,TimeSpan.FromMilliseconds(95)) {FillBehavior=FillBehavior.Stop});
            ((TranslateTransform)content.RenderTransform).BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(4,0,TimeSpan.FromMilliseconds(120)) { EasingFunction=ease,FillBehavior=FillBehavior.Stop });
        }
    }
    private void Home()
    {
        Heading("Микрофон","Нажмите на значок или используйте горячую клавишу.");
        var hero=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
        var row=new DockPanel();
        var surface=new Border {Child=row,CornerRadius=new CornerRadius(18),Padding=new Thickness(22),Margin=new Thickness(0,0,0,16)};
        surface.SetResourceReference(Border.BackgroundProperty,"PanelBrush");
        content.Children.Add(surface);
        var toggle=Button(symbol,()=> { vm.Toggle(); if(vm.Settings.Animations) { var scale=new ScaleTransform(1,1); symbol.RenderTransformOrigin=new Point(.5,.5); symbol.RenderTransform=scale; var a=new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(220)) { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop }; scale.BeginAnimation(ScaleTransform.ScaleXProperty,a); scale.BeginAnimation(ScaleTransform.ScaleYProperty,a); } });
        toggle.Width=116; toggle.Height=116; toggle.Padding=new Thickness(10);
        toggle.Margin=new Thickness(0,0,22,0);
        toggle.SetResourceReference(Control.BackgroundProperty,"InputBrush");
        row.Children.Add(toggle);
        row.Children.Add(hero);
        var status=new TextBlock { FontSize=24,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4) }; status.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.Status))); hero.Children.Add(status);
        var detail=Muted("",new Thickness(0,0,0,12));  detail.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.StatusDetail))); hero.Children.Add(detail);
        var shortcut=new WrapPanel();
        shortcut.Children.Add(Muted("Горячая клавиша",new Thickness(0,4,12,0)));
        hotkeyLabel.FontWeight=FontWeights.SemiBold;
        hotkeyLabel.TextWrapping=TextWrapping.Wrap;
        var key=Button(hotkeyLabel,()=>ShowPage(3));
        key.ToolTip="Изменить горячую клавишу";
        key.Padding=new Thickness(12,4,12,4);
        key.MinHeight=28;
        key.Margin=new Thickness(0);
        shortcut.Children.Add(key);
        hero.Children.Add(shortcut);
        var card=Card("Источник звука");
        card.Children.Add(Muted("В режиме «По умолчанию в Windows» микрофон меняется вместе с системным устройством ввода.",new Thickness(0,0,0,4)));
        var deviceRow=new FrameworkElementFactory(typeof(StackPanel));deviceRow.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        var deviceIcon=new FrameworkElementFactory(typeof(TextBlock));deviceIcon.SetValue(TextBlock.TextProperty,"\uE720");deviceIcon.SetValue(TextBlock.FontFamilyProperty,new FontFamily("Segoe Fluent Icons"));deviceIcon.SetValue(TextBlock.FontSizeProperty,19.0);deviceIcon.SetValue(TextBlock.MarginProperty,new Thickness(0,0,12,0));deviceIcon.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);deviceIcon.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");deviceRow.AppendChild(deviceIcon);
        var deviceText=new FrameworkElementFactory(typeof(TextBlock)); deviceText.SetBinding(TextBlock.TextProperty,new Binding("Name")); deviceText.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush"); deviceText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis); deviceText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);deviceText.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);deviceRow.AppendChild(deviceText);
        var devices=new ComboBox { ItemTemplate=new DataTemplate { VisualTree=deviceRow },SelectedValuePath="Id",MinHeight=58,ToolTip="Выберите устройство. Список обновляется при открытии." };
        bool filling=false;
        var active=Muted("",new Thickness(0,0,0,4));
        var listed=vm.Audio.Devices;
        void Populate() {
            filling=true;
            try {
                listed=vm.Audio.Devices;
                var options=listed.Prepend(new AudioDevice("","По умолчанию в Windows")).ToList();
                if(vm.Audio.PreferredId!="" && !listed.Any(d=>d.Id==vm.Audio.PreferredId))
                    options.Add(new AudioDevice(vm.Audio.PreferredId,"Выбранный микрофон недоступен"));
                devices.ItemsSource=options;
                devices.SelectedValue=vm.Audio.PreferredId;
            } finally { filling=false; }
        }
        void SyncDevices() {
            if(!ReferenceEquals(listed,vm.Audio.Devices) || devices.SelectedValue as string!=vm.Audio.PreferredId)Populate();
            active.Text=vm.Audio.Available ? "Сейчас используется · "+vm.Audio.SelectedName : "Нет доступного сигнала";
        }
        SyncDevices();
        vm.Audio.StateChanged+=SyncDevices; disposals.Add(()=>vm.Audio.StateChanged-=SyncDevices);
        async System.Threading.Tasks.Task LoadInputs()
        {
            try { await vm.Audio.RefreshListAsync(); }
            catch(Exception ex) { vm.Report("Не удалось обновить список микрофонов. "+ex.Message); }
        }
        devices.DropDownOpened+=async (_,_)=>await LoadInputs();
        devices.SelectionChanged+=(_,_)=> { if(!filling && devices.SelectedValue is string id) vm.Select(id); };
        var pickerRow=new Grid();pickerRow.ColumnDefinitions.Add(new ColumnDefinition());pickerRow.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
        pickerRow.Children.Add(devices);
        var refresh=Button(new TextBlock {Text="\uE72C",FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=18},async ()=>{ await LoadInputs(); await vm.Audio.PollAsync(); });refresh.Width=52;refresh.Height=58;refresh.Margin=new Thickness(10,8,0,16);refresh.ToolTip="Обновить список микрофонов";System.Windows.Automation.AutomationProperties.SetName(refresh,"Обновить список микрофонов");Grid.SetColumn(refresh,1);pickerRow.Children.Add(refresh);card.Children.Add(pickerRow);
        card.Children.Add(active);
        card.Children.Add(meter); card.Children.Add(level);
        card.Children.Add(Muted("Скажите пару слов, чтобы проверить сигнал.",new Thickness(0,8,0,0)));
        Check(card,"Синхронизировать состояние в фоне",vm.Settings.AutoSync,v=>vm.Settings.AutoSync=v);
        card.Children.Add(Muted("MicMute управляет только выбранным устройством.",new Thickness(0,6,0,0)));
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
        combo.SelectionChanged+=(_,_)=> { if(combo.SelectedItem is string s) { setter(s); Commit(page==1); } }; parent.Children.Add(combo);
    }
    private void Range(StackPanel parent,string label,double min,double max,double current,Action<double> setter,string format="0.00")
    {
        var text=new TextBlock { Text=label+" · "+current.ToString(format) }; parent.Children.Add(text);
        var slider=new Slider { Minimum=min,Maximum=max,Value=current,TickFrequency=(max-min)/20,IsSnapToTickEnabled=true };
        bool dirty=false;
        void SaveRange() { if(dirty){dirty=false;Commit();} }
        slider.ValueChanged+=(_,_)=>{ dirty=true; setter(slider.Value); text.Text=label+" · "+slider.Value.ToString(format); };
        slider.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,new System.Windows.Controls.Primitives.DragCompletedEventHandler((_,_)=>SaveRange()));
        slider.PreviewMouseLeftButtonUp+=(_,_)=>SaveRange(); slider.PreviewKeyUp+=(_,_)=>SaveRange(); parent.Children.Add(slider);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd,int index);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    private static Button CreateWindowControlButton(string glyph,string tooltip,bool isClose=false)
    {
        var icon=new TextBlock { Text=glyph,FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=10,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap };
        var button=new Button { Content=icon,ToolTip=tooltip,Width=46,Height=32,MinHeight=32,Padding=new Thickness(0),Margin=new Thickness(2,0,0,0),Background=Brushes.Transparent,Focusable=false };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button,true);
        System.Windows.Automation.AutomationProperties.SetName(button,tooltip);
        // Подсветка берётся из ресурсов темы: кнопки видны и в светлой, и в стеклянной теме.
        button.MouseEnter+=(_,_)=> { button.SetResourceReference(Control.BackgroundProperty,isClose ? "DangerBrush" : "InputBrush"); if(isClose) icon.Foreground=Brushes.White; };
        button.MouseLeave+=(_,_)=> { button.Background=Brushes.Transparent; icon.ClearValue(TextBlock.ForegroundProperty); };
        return button;
    }

    public void ShutdownView() { usingPreview?.Dispose(); timer.Stop(); vm.Changed-=UpdateState; foreach(var dispose in disposals) dispose(); }
}
