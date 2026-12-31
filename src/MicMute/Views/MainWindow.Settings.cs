using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using MicMute.Services;
namespace MicMute.Views;
public sealed partial class MainWindow
{
    private void Appearance()
    {
        Heading("Оформление","Семь тем. Ваши цвета и привычный интерфейс.");
        var c=Card("Тема и цвет");
        string[] names={"Чёрная","Тёмная","Белая","Зелёная","Красная","Стеклянная","Своя тема"};
        Choice(c,"Тема",names,names[Math.Max(0,Array.IndexOf(ThemeService.Themes,vm.Settings.Theme))],v=> { vm.Settings.Theme=ThemeService.Themes[Array.IndexOf(names,v)]; });
        string[] colors={"Мятный","Голубой","Лавандовый","Коралловый","Золотой","Бирюзовый","Оранжевый","Розовый","Лаймовый","Фиолетовый","Бордовый","Небесный","Изумрудный","Медный","Белый"};
        string[] codes={"#45D99A","#68A8FF","#C69CFF","#FF6875","#E9C46A","#2DD4BF","#FB923C","#F472B6","#A3E635","#8B5CF6","#991B1B","#0EA5E9","#10B981","#B45309","#FFFFFF"};
        int accentIndex=Array.FindIndex(codes,x=>ThemeService.ValidColor(x,"")==ThemeService.ValidColor(vm.Settings.Accent,""));
        Choice(c,"Акцент",colors.Concat(new[]{"Свой цвет"}).ToArray(),accentIndex<0?"Свой цвет":colors[accentIndex],v=>{int i=Array.IndexOf(colors,v);if(i>=0)vm.Settings.Accent=codes[i];});
        ColorButton(c,"Свой цвет акцента",()=>vm.Settings.Accent,v=>vm.Settings.Accent=v);
        var custom=Card("Создать свою тему");
        custom.Children.Add(Muted("Выберите фон, карточки и текст, затем примените свою тему. Подберите контрастный цвет текста. Своя тема сохраняется и доступна до следующего изменения.",new Thickness(0,0,0,8)));
        ColorButton(custom,"Цвет фона",()=>vm.Settings.CustomBackground,v=>vm.Settings.CustomBackground=v);
        ColorButton(custom,"Цвет карточек",()=>vm.Settings.CustomPanel,v=>vm.Settings.CustomPanel=v);
        ColorButton(custom,"Цвет текста",()=>vm.Settings.CustomText,v=>vm.Settings.CustomText=v);
        var themeActions=new WrapPanel();
        themeActions.Children.Add(Button("Применить свою тему",()=>{vm.Settings.Theme="Custom";Commit(true);}));
        themeActions.Children.Add(Button("Сбросить к значениям по умолчанию",()=>{
            vm.Settings.CustomBackground="#141820";
            vm.Settings.CustomPanel="#242C38";
            vm.Settings.CustomText="#F4F5F6";
            Commit(true);
        }));
        custom.Children.Add(themeActions);
        Range(c,"Непрозрачность окна",.5,1,vm.Settings.Opacity,v=>vm.Settings.Opacity=v);
        Range(c,"Масштаб интерфейса",.8,1.4,vm.Settings.UiScale,v=>vm.Settings.UiScale=v);
        Check(c,"Анимации интерфейса",vm.Settings.Animations,v=>vm.Settings.Animations=v);
        c.Children.Add(Muted("Glass использует системное размытие Windows 11 и полупрозрачные поверхности. На неподдерживаемой системе оформление остаётся прозрачным без гарантии размытия.",new Thickness(0,12,0,0)));
    }
    private void Sounds()
    {
        Heading("Звуки","Короткие авторские сигналы без системных звуков Windows.");
        var c=Card("Звуковая палитра"); Check(c,"Включить звуки",vm.Settings.SoundsEnabled,v=>vm.Settings.SoundsEnabled=v);
        Choice(c,"Пресет",new[]{"Soft","Click","Glass","Digital","Minimal"},vm.Settings.SoundPreset,v=>vm.Settings.SoundPreset=v);
        var previews=new WrapPanel(); foreach(string preset in new[]{"Soft","Click","Glass","Digital","Minimal"}) previews.Children.Add(Button("▶ "+preset,()=>{vm.Sounds.Preview(preset,vm.Settings);UpdateState();})); c.Children.Add(previews);
        var states=new WrapPanel();
        states.Children.Add(Button("▶ Микрофон включён",()=>{vm.Sounds.Play("on",vm.Settings);UpdateState();}));
        states.Children.Add(Button("▶ Микрофон выключен",()=>{vm.Sounds.Play("off",vm.Settings);UpdateState();}));c.Children.Add(states);
        c.Children.Add(Muted("Эти кнопки проверяют только звук, не переключая микрофон. Если тишина — проверьте громкость MicMute в микшере Windows и выбранное устройство вывода.",new Thickness(0,8,0,8)));
        Range(c,"Общая громкость",0,1,vm.Settings.Volume,v=>vm.Settings.Volume=v);
        Range(c,"Громкость интерфейсных эффектов",0,1,vm.Settings.EffectsVolume,v=>vm.Settings.EffectsVolume=v);
        CustomSound(true); CustomSound(false);
    }
    private void CustomSound(bool on)
    {
        var c=Card(on ? "Звук включения" : "Звук выключения");
        Range(c,on ? "Громкость включения" : "Громкость выключения",0,1,on ? vm.Settings.OnVolume : vm.Settings.OffVolume,v=> {if(on)vm.Settings.OnVolume=v;else vm.Settings.OffVolume=v;});
        var selected=on ? vm.Settings.OnPreset : vm.Settings.OffPreset;
        Choice(c,"Встроенный звук",new[]{"Soft","Click","Glass","Digital","Minimal"},string.IsNullOrEmpty(selected)?vm.Settings.SoundPreset:selected,v=> {if(on)vm.Settings.OnPreset=v;else vm.Settings.OffPreset=v;});
        string path=on ? vm.Settings.CustomOnSound : vm.Settings.CustomOffSound;
        c.Children.Add(Muted(string.IsNullOrEmpty(path) ? "Используется встроенный пресет" : System.IO.Path.GetFileName(path),new Thickness(0,0,0,8)));
        var row=new WrapPanel(); row.Children.Add(Button("Импорт WAV / MP3 / OGG",()=> {
            var dialog=new OpenFileDialog { Filter="Звуковые файлы|*.wav;*.mp3;*.ogg",Title="Короткий звук до 30 секунд" };
            if(dialog.ShowDialog(this)!=true) return;
            try { var imported=vm.Sounds.Import(dialog.FileName); if(on) vm.Settings.CustomOnSound=imported; else vm.Settings.CustomOffSound=imported; Commit(true); }
            catch(Exception ex) { vm.Report(ex.Message); }
        }));
        row.Children.Add(Button("▶ Прослушать",()=> { vm.Sounds.Play(on ? "on" : "off",vm.Settings); UpdateState(); }));
        row.Children.Add(Button("Вернуть пресет",()=>{ if(on) vm.Settings.CustomOnSound=""; else vm.Settings.CustomOffSound=""; Commit(true); })); c.Children.Add(row);
    }
    private void HotkeySettings()
    {
        Heading("Горячая клавиша","Работает глобально, даже когда окно скрыто."); var c=Card("Комбинация");
        Check(c,"Включить горячую клавишу",vm.Settings.HotkeyEnabled,v=>vm.Settings.HotkeyEnabled=v);
        var capture=Button(HotkeyText(),()=>{}); bool recording=false;
        capture.Click+=(_,_)=>{recording=true;if(Hotkeys!=null)Hotkeys.Suspended=true;capture.Content="Нажмите комбинацию… Esc — отмена";capture.Focus();};
        capture.LostKeyboardFocus+=(_,_)=> {recording=false;if(Hotkeys!=null)Hotkeys.Suspended=false;capture.Content=HotkeyText();};
        disposals.Add(()=> {if(Hotkeys!=null)Hotkeys.Suspended=false;});
        capture.PreviewKeyDown+=(_,e)=> {
            if(!recording) return; e.Handled=true;
            Key key=e.Key==Key.System ? e.SystemKey : e.Key;
            if(key==Key.Escape) {recording=false;if(Hotkeys!=null)Hotkeys.Suspended=false;capture.Content=HotkeyText();return;}
            if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
            var mods=Keyboard.Modifiers; uint flags=((mods&ModifierKeys.Alt)!=0?1u:0)|((mods&ModifierKeys.Control)!=0?2u:0)|((mods&ModifierKeys.Shift)!=0?4u:0)|((mods&ModifierKeys.Windows)!=0?8u:0);
            uint requested=(uint)KeyInterop.VirtualKeyFromKey(key);
            if(Hotkeys!=null && !Hotkeys.Register(vm.Settings.HotkeyEnabled,flags,requested)) {vm.Report(Hotkeys.Error);return;}
            vm.Settings.HotkeyKey=requested; vm.Settings.HotkeyModifiers=flags; recording=false; if(Hotkeys!=null)Hotkeys.Suspended=false; capture.Content=HotkeyText(); Commit();
        };
        c.Children.Add(capture); c.Children.Add(Muted("Нажмите кнопку, затем нужную клавишу или комбинацию. Бинд не блокирует ввод: назначенная буква продолжит печататься в чате. Удержание считается одним нажатием. Для чатов удобнее комбинация Ctrl + Shift + M или функциональная клавиша. Другие приложения могут использовать тот же бинд.",new Thickness(0,12,0,0)));
    }
    private void Visuals()
    {
        Heading("Оверлей и мини-кнопка","Два разных способа видеть состояние микрофона вне главного окна.");
        var intro=Card("Что выбрать?");
        intro.Children.Add(Muted("Оверлей — короткая надпись MIC ON / MIC OFF после переключения. Исчезает сама и пропускает все клики.\n\nМини-кнопка — постоянная иконка поверх окон. Нажмите её для переключения микрофона или перетащите мышью.",new Thickness(0)));
        var c=Card("Временное уведомление — оверлей"); Check(c,"Показывать оверлей после переключения",vm.Settings.OverlayEnabled,v=>vm.Settings.OverlayEnabled=v);
        c.Children.Add(Button("Показать пример MIC ON / MIC OFF",()=>PreviewOverlayRequested?.Invoke()));
        c.Children.Add(Muted("Работает и после закрытия окна в трей. Пример проверяет расположение; для показа по бинду включите переключатель выше и оба состояния ниже. Общая видимость задаётся внизу страницы.",new Thickness(0,8,0,8)));
        Check(c,"Показывать при включении",vm.Settings.OverlayOn,v=>vm.Settings.OverlayOn=v); Check(c,"Показывать при выключении",vm.Settings.OverlayOff,v=>vm.Settings.OverlayOff=v);
        Range(c,"Длительность, секунды",1,3,vm.Settings.OverlaySeconds,v=>vm.Settings.OverlaySeconds=v,"0.0");
        string[] positions={"TopRight","TopLeft","BottomRight","BottomLeft"};
        string[] positionNames={"Справа вверху","Слева вверху","Справа внизу","Слева внизу"};
        Choice(c,"Угол экрана",positionNames,positionNames[Math.Max(0,Array.IndexOf(positions,vm.Settings.OverlayPosition))],v=>vm.Settings.OverlayPosition=positions[Array.IndexOf(positionNames,v)]);
        Range(c,"Размер Overlay",.75,1.5,vm.Settings.OverlaySize,v=>vm.Settings.OverlaySize=v);
        var w=Card("Постоянная мини-кнопка"); Check(w,"Показывать кнопку микрофона поверх окон",vm.Settings.WidgetEnabled,v=>vm.Settings.WidgetEnabled=v);
        Range(w,"Размер мини-иконки",56,140,vm.Settings.WidgetSize,v=>vm.Settings.WidgetSize=v,"0");
        Check(w,"Поверх остальных окон",vm.Settings.WidgetTopmost,v=>vm.Settings.WidgetTopmost=v);
        Check(w,"Показывать только при наведении",vm.Settings.WidgetHoverOnly,v=>vm.Settings.WidgetHoverOnly=v);
        Check(w,"Сохранять положение",vm.Settings.SaveWidgetPosition,v=>vm.Settings.SaveWidgetPosition=v);
        w.Children.Add(Button("Сбросить положение",()=>{vm.Settings.WidgetX=double.MinValue;vm.Settings.WidgetY=double.MinValue;Commit();}));
        var common=Card("Экран и видимость — для обоих элементов"); Range(common,"Видимость (1 — непрозрачно)",.2,1,vm.Settings.VisualOpacity,v=>vm.Settings.VisualOpacity=v);
        var monitors=System.Windows.Forms.Screen.AllScreens.Select((s,i)=>$"{i+1}: {s.DeviceName}").ToArray();
        Choice(common,"Монитор",monitors,monitors[Math.Clamp(vm.Settings.Monitor,0,monitors.Length-1)],v=>vm.Settings.Monitor=Array.IndexOf(monitors,v));
        Check(common,"Анимации Overlay и виджета",vm.Settings.VisualAnimations,v=>vm.Settings.VisualAnimations=v);
        Check(common,"Отключить все визуальные уведомления и виджет",vm.Settings.DisableVisuals,v=>vm.Settings.DisableVisuals=v);
        common.Children.Add(Muted("Overlay не перехватывает клики и фокус. В эксклюзивном полноэкранном режиме и при ограничениях античита он может быть скрыт. Рекомендуется безрамочный режим игры.",new Thickness(0,12,0,0)));
    }
    private void Notifications()
    {
        Heading("Уведомления","Только нужные сообщения."); var c=Card("Windows");
        Check(c,"Уведомлять при переключении микрофона",vm.Settings.Notifications,v=>vm.Settings.Notifications=v);
        Check(c,"Сообщать о работе в фоне",vm.Settings.BackgroundNotification,v=>vm.Settings.BackgroundNotification=v);
        c.Children.Add(Muted("Оформлением уведомлений управляет Windows. Режим «Не беспокоить» может их скрывать. Для игр удобнее короткий Overlay.",new Thickness(0,12,0,0)));
    }
    private void General()
    {
        Heading("Общие","Поведение приложения и обслуживание.");var c=Card("Запуск и закрытие");
        Check(c,"Запускать вместе с Windows",vm.Settings.StartWithWindows,v=> { try{DesktopService.SetStartup(v);vm.Settings.StartWithWindows=v;}catch(Exception ex){vm.Report(ex.Message);} });
        Check(c,"Запускать свёрнутым",vm.Settings.StartMinimized,v=>vm.Settings.StartMinimized=v);
        Check(c,"При минимизации скрывать в трей",vm.Settings.MinimizeToTray,v=>vm.Settings.MinimizeToTray=v);
        c.Children.Add(new TextBlock { Text="При закрытии окна" });
        string[] ids={"Tray","Overlay","Both","Exit"};string[] names={"Скрыть окно, оставить в трее","Скрыть окно и включить мини-кнопку","Трей и постоянная мини-кнопка","Завершить приложение"};
        Choice(c,"Поведение",names,names[Math.Max(0,Array.IndexOf(ids,vm.Settings.CloseBehavior))],v=>vm.Settings.CloseBehavior=ids[Array.IndexOf(names,v)]);
        var maintenance=Card("Обслуживание");maintenance.Children.Add(Button("Проверить обновления",()=> {
            var url=UpdateService.ReleaseUrl;
            if(url==null) { vm.Report("Репозиторий обновлений ещё не задан. Укажите RepositoryUrl в проекте перед публикацией; автоматическая проверка не настроена."); return; }
            Process.Start(new ProcessStartInfo(url) { UseShellExecute=true });
        }));
        maintenance.Children.Add(Button("Сбросить настройки",()=> {
            if(System.Windows.MessageBox.Show(this,"Сбросить настройки MicMute? Системное состояние микрофона не изменится.","Сброс",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            DesktopService.SetStartup(false); vm.Reset(); Commit(true);
        }));
        maintenance.Children.Add(Muted("Настройки и импортированные звуки: "+SettingsService.DataDirectory,new Thickness(0,12,0,0)));
    }
}
