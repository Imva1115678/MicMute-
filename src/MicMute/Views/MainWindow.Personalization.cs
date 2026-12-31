using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MicMute.Models;
namespace MicMute.Views;
public sealed partial class MainWindow
{
    private void ColorButton(StackPanel panel,string label,Func<string> get,Action<string> set)
    {
        var swatch=new Border { Width=22,Height=22,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,0,10,0),Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Services.ThemeService.ValidColor(get(),"#45D99A"))) };
        var row=new StackPanel { Orientation=Orientation.Horizontal };row.Children.Add(swatch);row.Children.Add(new TextBlock {Text=label});
        panel.Children.Add(Button(row,()=> {
            // Создаем современное окно выбора цвета
            var colorWindow = new ModernColorPicker(get(), (selectedColor) => {
                set(selectedColor);
                Commit(true);
            });
            colorWindow.Owner = this;
            colorWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            colorWindow.ShowDialog();
        }));
    }
    private void Mascots()
    {
        Heading("Питомцы","Перетащите питомца, чтобы закрепить его на экране. Нажмите на него, чтобы поздороваться.");
        var pets=vm.Settings.Mascots;
        var c=Card($"Ваши питомцы  ·  {pets.Count} из 3");
        Check(c,"Показывать питомцев",vm.Settings.MascotsEnabled,v=>vm.Settings.MascotsEnabled=v);
        var gallery=new System.Windows.Controls.Primitives.UniformGrid {Columns=2,Margin=new Thickness(0,6,0,6)};
        gallery.SizeChanged+=(_,e)=>gallery.Columns=e.NewSize.Width<510?1:2;
        foreach(string kind in new[]{"Микрофон","Claude"}) {
            var tile=new StackPanel();
            var header=new DockPanel {Margin=new Thickness(4,4,4,10)};
            header.Children.Add(new BeautifulMascot {Kind=kind,Width=58,Height=58,AnimationsEnabled=false});
            var info=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
            int count=pets.Count(p=>p.Kind==kind);
            info.Children.Add(new TextBlock {Text=kind,FontSize=16,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            info.Children.Add(Muted(count==0?"Можно добавить":$"В группе · {count}",new Thickness(0,2,0,0)));
            header.Children.Add(info);
            tile.Children.Add(header);
            var actions=new System.Windows.Controls.Primitives.UniformGrid {Rows=1};
            var add=Button("+ Добавить",()=>{
                if(pets.Count>=3)return;
                pets.Add(new MascotSettings {Kind=kind});
                Commit(true);
            });
            add.IsEnabled=pets.Count<3;
            add.Padding=new Thickness(5,8,5,8);
            actions.Children.Add(add);
            if(count>0) {
                var remove=Button("Убрать",()=>{pets.Remove(pets.Last(p=>p.Kind==kind));Commit(true);});
                remove.ToolTip="Убрать последнего питомца этого вида";
                remove.Padding=add.Padding;
                actions.Children.Add(remove);
            }
            tile.Children.Add(actions);
            var frame=new Border {Child=tile,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),
                Padding=new Thickness(10),Margin=new Thickness(0,0,8,0)};
            frame.SetResourceReference(Border.BorderBrushProperty,"InputBrush");
            gallery.Children.Add(frame);
        }
        c.Children.Add(gallery);
        c.Children.Add(Button("Вернуть на основной экран",()=>{
            foreach(var p in pets){p.X=double.MinValue;p.Y=double.MinValue;}
            Commit();
        }));
        c.Children.Add(Muted("Claude — неофициальный персонаж по мотивам символа Anthropic. Работает без сети.",new Thickness(0,4,0,0)));
        var phrases=Card("Общение");
        Check(phrases,"Показывать добрые фразы",vm.Settings.MascotPhrases,v=>vm.Settings.MascotPhrases=v);
        phrases.Children.Add(Muted("У каждого свои ответы на клик. Во время прогулок, прыжков и праздников реплики меняются.",new Thickness(0,0,0,8)));
        var movement=Card("Движение и мимика");
        Check(movement,"Анимации и прыжки",vm.Settings.MascotAnimations,v=>vm.Settings.MascotAnimations=v);
        Check(movement,"Гулять рядом с закреплённым местом",vm.Settings.MascotWalking,v=>vm.Settings.MascotWalking=v);
        Check(movement,"Следить взглядом за курсором",vm.Settings.MascotFollowCursor,v=>vm.Settings.MascotFollowCursor=v);
        Check(movement,"Открывать рот, когда вы говорите",vm.Settings.MascotLipSync,v=>vm.Settings.MascotLipSync=v);
        Check(movement,"Печатать на маленькой клавиатуре вместе с вами",vm.Settings.MascotTyping,v=>vm.Settings.MascotTyping=v);
        Check(phrases,"Желать спокойной ночи при закрытии окон вечером",vm.Settings.MascotBedtime,v=>vm.Settings.MascotBedtime=v);
        movement.Children.Add(Muted("Эмоции появляются каждые 30–180 секунд. Питомцы реагируют на нажатия клавиш и уровень звука. Текст и звук не записываются.",new Thickness(0,4,0,12)));
        Check(phrases,"Дружить и играть вместе",vm.Settings.MascotFriendship,v=>vm.Settings.MascotFriendship=v);
        phrases.Children.Add(Muted("Вечером питомцы замечают, если вы закрыли несколько окон подряд. Названия и содержимое окон они не читают.",new Thickness(0,6,0,0)));
        var sound=Card("Голос питомцев");
        Check(sound,"Тихие звуковые реакции",vm.Settings.MascotSounds,v=>vm.Settings.MascotSounds=v);
        Range(sound,"Громкость питомцев",0,1,vm.Settings.MascotVolume,v=>vm.Settings.MascotVolume=v);
        sound.Children.Add(Button("▶ Проверить реакцию",()=> {usingPreview?.Dispose();usingPreview=new Services.SoundService();usingPreview.PlayMascot(true,vm.Settings.MascotVolume);}));
    }
    private Services.SoundService? usingPreview;
}
