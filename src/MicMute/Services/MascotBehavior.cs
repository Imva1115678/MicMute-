using System;
namespace MicMute.Services;

// Only the scheduled event enters this lottery; interactions never reroll it.
public static class MascotBehavior
{
    public static TimeSpan NextDelay(Random random) => TimeSpan.FromSeconds(random.Next(30,181));
    public static string ChooseEmotion(int roll) => roll switch {
        <0 or >=100 => throw new ArgumentOutOfRangeException(nameof(roll)),
        0 => "Golden", <26 => "Joy", <51 => "Hop", <76 => "Wander", _ => "Confetti"
    };
    public static double MoveTowards(double current,double target,double maximumStep)
        => current+Math.Clamp(target-current,-maximumStep,maximumStep);
    public static bool IsNight(int hour) => hour>=21 || hour<6;
    public static bool MayBeBedtime(int hour,int previousWindows,int currentWindows,TimeSpan interval)
        => IsNight(hour) && previousWindows>=3 && currentWindows<=previousWindows-3 && interval.TotalSeconds is >=1 and <=25;
    public static string Welcome(int hour,bool startup,TimeSpan uptime) => startup&&uptime.TotalMinutes<=15
        ? hour<6?"Доброй ночи! Пусть всё будет спокойно 🌙":hour<12?"Доброе утро! Хорошего начала дня ☀":hour<18?"Добрый день! Рад начать его с тобой":"Добрый вечер! Уютного тебе вечера"
        : "Рад тебя видеть! Я рядом";
    public static readonly string[] KindPhrases = {
        "Ты молодец. Не забывай об этом!", "Пусть сегодня будет повод улыбнуться", "Я рядом. Всё получится!",
        "Обнимаю маленькими лапками", "Можно сделать маленький перерыв", "У тебя свой темп. Всё хорошо",
        "Лови лучик хорошего настроения!", "Спасибо, что заглянул ко мне", "Желаю тебе уютного дня",
        "Шаг за шагом — и всё получится", "Не забывай отдыхать и пить воду", "Твои старания важны",
        "Пусть дела идут легко", "Держи невидимую пятюню!", "Как здорово быть рядом", "Сегодня ты уже многое сделал",
        "Оставь немного времени для себя", "Маленькая радость тоже радость", "Пусть тебе повезёт!", "Я верю в тебя",
        "Плечи вниз. Вдох. Ты справишься", "Улыбнись, если хочется", "Тут стало уютнее с тобой", "Береги себя, пожалуйста",
        "Отправляю тебе капельку тепла", "Пусть впереди будет что-то приятное", "Ты заслужил добрые слова", "Хорошо, что ты здесь"
    };
}

// A separate shuffled deck per occasion keeps rapid clicks from repeating lines.
public sealed class MascotDialogue(Random random)
{
    private static readonly string[] Pixel = [
        "Дай пять! У меня лапка как раз квадратная", "Я тут по пикселям собираю уют",
        "Один пиксель тебе, один мне", "Смотри, как я умею махать!",
        "Я приберёг тебе тёплый уголок", "Сосчитаем лапки? Я сбился на трёх",
        "Из маленьких квадратиков вышли большие обнимашки", "У меня все четыре лапки за тебя!"
    ];
    private static readonly string[] Mic = [
        "Тук-тук! А вот и я", "Лови пятюню на счёт три!",
        "Мне щекотно за ушком. Где-то тут", "Улыбка тебе в подарок!",
        "Как раз репетирую обнимашки", "Раз, два… и мы уже друзья!",
        "Тебе тоже нравится этот ритм?", "Можно я побуду твоим талисманом?"
    ];
    private static readonly string[] Joy = [
        "Привет из моего уголка!", "Машу тебе изо всех сил!", "Ой, как я рад тебя видеть!", "Поймал улыбку. Передаю тебе!"
    ];
    private static readonly string[] Hop = [
        "Смотри, я почти летаю!", "Ещё чуть-чуть и до облаков!", "Прыг! И мягкая посадка", "У меня в пятках пружинки!"
    ];
    private static readonly string[] Wander = [
        "Пойду разомну лапки", "Прогуляемся вместе?", "Сколько шагов до края стола?", "Ищу солнечное местечко"
    ];
    private static readonly string[] Confetti = [
        "Ура! Маленький праздник!", "Поймай золотую бумажку!", "Салют в твою честь!", "Сегодня дождь из конфетти!"
    ];
    private readonly System.Collections.Generic.Dictionary<string[],int[]> decks = new();
    private readonly System.Collections.Generic.Dictionary<string[],int> positions = new();

    public string Next(string kind,string occasion)
    {
        var lines=occasion switch {
            "Click" => kind=="Claude" ? Pixel : Mic,
            "Joy" => Joy, "Hop" => Hop, "Wander" => Wander, "Confetti" => Confetti,
            _ => MascotBehavior.KindPhrases
        };
        if(!decks.TryGetValue(lines,out var order)) {
            decks[lines]=order=new int[lines.Length];
            for(int i=0;i<order.Length;i++)order[i]=i;
            random.Shuffle(order);
            positions[lines]=0;
        }
        int index=positions[lines];
        if(index==order.Length) {
            int previous=order[^1];
            random.Shuffle(order);
            if(order[0]==previous)(order[0],order[1])=(order[1],order[0]);
            index=0;
        }
        positions[lines]=index+1;
        return lines[order[index]];
    }
}
