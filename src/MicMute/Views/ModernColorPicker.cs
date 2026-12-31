using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MicMute.Views;

public sealed class ModernColorPicker : Window
{
    public delegate void ColorSelectedHandler(string hexColor);

    private readonly Action<string> onSelected;
    private readonly Border previewSwatch;
    private readonly TextBlock hexLabel;
    private readonly Slider rSlider, gSlider, bSlider;
    private readonly TextBlock rValue, gValue, bValue;

    public ModernColorPicker(string currentColor, Action<string> handler)
    {
        onSelected = handler;

        Title = "Выбор цвета";
        Width = 480; Height = 560;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Color start;
        try { start = (Color)ColorConverter.ConvertFromString(currentColor); }
        catch { start = Color.FromRgb(69, 217, 154); }

        var shell = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(250, 22, 25, 31)),
            CornerRadius = new CornerRadius(20),
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        shell.Effect = new System.Windows.Media.Effects.DropShadowEffect
        { BlurRadius = 40, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black };

        var root = new Grid { Margin = new Thickness(24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());

        // --- Заголовок ---
        var header = new Grid { Height = 44, Margin = new Thickness(0, 0, 0, 16) };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var title = new TextBlock
        {
            Text = "Выбор цвета",
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);

        var close = new Button
        {
            Content = "✕", Width = 36, Height = 36,
            Foreground = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand, FontSize = 16,
            Template = FlatButtonTemplate()
        };
        close.Click += (s, e) => Close();
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // --- Контент ---
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = new StackPanel();
        Grid.SetRow(scroll, 1);
        scroll.Content = body;
        root.Children.Add(scroll);

        // Текущий цвет
        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 20) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition());

        previewSwatch = new Border
        {
            Width = 72, Height = 72,
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(start),
            BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        topRow.Children.Add(previewSwatch);

        var hexBox = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        hexLabel = new TextBlock
        {
            Text = HexOf(start),
            FontSize = 22,
            FontFamily = new FontFamily("Consolas"),
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        };
        hexBox.Children.Add(hexLabel);
        hexBox.Children.Add(new TextBlock
        {
            Text = "Нажмите на палитру или настройте RGB",
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
            Foreground = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255))
        });
        Grid.SetColumn(hexBox, 1);
        topRow.Children.Add(hexBox);
        body.Children.Add(topRow);

        // Палитра пресетов
        body.Children.Add(SectionLabel("Палитра"));
        string[] swatches =
        {
            "#FF5252", "#FF6B8E", "#FF8A65", "#FFB74D", "#FFD54F", "#FFF176", "#E6EE9C", "#C5E1A5",
            "#9CCC65", "#66BB6A", "#4DB6AC", "#4DD0E1", "#4FC3F7", "#64B5F6", "#7986CB", "#9575CD",
            "#B39DDB", "#BA68C8", "#F06292", "#A1887F", "#90A4AE", "#546E7A", "#455A64", "#37474F",
            "#45D99A", "#68A8FF", "#C69CFF", "#2DD4BF", "#FB923C", "#F472B6", "#8B5CF6", "#10B981"
        };
        var palette = new UniformGrid { Columns = 8, Margin = new Thickness(0, 0, 0, 20) };
        foreach (var hex in swatches)
        {
            var swColor = (Color)ColorConverter.ConvertFromString(hex);
            var btn = new Button
            {
                Width = 40, Height = 40,
                Margin = new Thickness(3),
                Background = new SolidColorBrush(swColor),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = hex,
                Template = SwatchTemplate()
            };
            btn.Click += (s, e) => SetColor(swColor);
            palette.Children.Add(btn);
        }
        body.Children.Add(palette);

        // RGB слайдеры
        body.Children.Add(SectionLabel("Точная настройка"));
        var rgbPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        rSlider = BuildSlider(rgbPanel, "R", start.R, 0, 255, out rValue, Color.FromRgb(255, 90, 90));
        gSlider = BuildSlider(rgbPanel, "G", start.G, 0, 255, out gValue, Color.FromRgb(90, 220, 120));
        bSlider = BuildSlider(rgbPanel, "B", start.B, 0, 255, out bValue, Color.FromRgb(90, 150, 255));
        rSlider.ValueChanged += (s, e) => ApplySliders();
        gSlider.ValueChanged += (s, e) => ApplySliders();
        bSlider.ValueChanged += (s, e) => ApplySliders();
        body.Children.Add(rgbPanel);

        // Кнопки
        var actions = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cancelBtn = new Button
        {
            Content = "Отмена", Height = 44, Margin = new Thickness(0, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
            FontSize = 14, Template = RoundedButtonTemplate(10)
        };
        cancelBtn.Click += (s, e) => Close();
        Grid.SetColumn(cancelBtn, 0);
        actions.Children.Add(cancelBtn);

        var applyBtn = new Button
        {
            Content = "Применить", Height = 44,
            Background = new SolidColorBrush(Color.FromRgb(69, 217, 154)),
            Foreground = new SolidColorBrush(Color.FromRgb(15, 20, 18)),
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
            FontSize = 14, FontWeight = FontWeights.SemiBold,
            Template = RoundedButtonTemplate(10)
        };
        applyBtn.Click += (s, e) =>
        {
            onSelected(hexLabel.Text);
            Close();
        };
        Grid.SetColumn(applyBtn, 2);
        actions.Children.Add(applyBtn);
        body.Children.Add(actions);

        shell.Child = root;
        Content = shell;

        MouseLeftButtonDown += (s, e) =>
        {
            if (e.OriginalSource is DependencyObject d && FindAncestor<Button>(d) == null) DragMove();
        };

        Opacity = 0;
        Loaded += (s, e) => BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private void SetColor(Color c)
    {
        rSlider.Value = c.R;
        gSlider.Value = c.G;
        bSlider.Value = c.B;
        ApplySliders();
    }

    private void ApplySliders()
    {
        var c = Color.FromRgb((byte)rSlider.Value, (byte)gSlider.Value, (byte)bSlider.Value);
        previewSwatch.Background = new SolidColorBrush(c);
        hexLabel.Text = HexOf(c);
        rValue.Text = ((int)rSlider.Value).ToString();
        gValue.Text = ((int)gSlider.Value).ToString();
        bValue.Text = ((int)bSlider.Value).ToString();
    }

    private Slider BuildSlider(StackPanel parent, string label, double value, double min, double max, out TextBlock valueText, Color accent)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

        var name = new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(name);

        var slider = new Slider
        {
            Minimum = min, Maximum = max, Value = value,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            Height = 24
        };
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);

        var val = new TextBlock
        {
            Text = ((int)value).ToString(),
            Foreground = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)),
            FontSize = 13, FontFamily = new FontFamily("Consolas"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetColumn(val, 2);
        row.Children.Add(val);

        parent.Children.Add(row);
        valueText = val;
        return slider;
    }

    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 0, 0, 10),
        Foreground = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255))
    };

    private static string HexOf(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static ControlTemplate FlatButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    private static ControlTemplate SwatchTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(UIElement.OpacityProperty, 1.0);
        var trigger = new Trigger { Property = IsMouseOverProperty, Value = true };
        trigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.75, border.Name));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        template.Triggers.Add(trigger);
        return template;
    }

    private static ControlTemplate RoundedButtonTemplate(double radius)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        var trigger = new Trigger { Property = IsMouseOverProperty, Value = true };
        trigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, border.Name));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        template.Triggers.Add(trigger);
        return template;
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
        }
        return null;
    }
}