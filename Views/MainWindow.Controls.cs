using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Avalonia.Styling;

namespace DndEncounters;

public partial class MainWindow
{
    private StackPanel Heading(string title, string subtitle)
    {
        var block = new StackPanel { Spacing = 5 };
        block.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 30, TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeight.Bold
        });
        block.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 14,
            Foreground = MutedBrushValue,
            TextWrapping = TextWrapping.Wrap
        });
        return block;
    }

    private Border Card(string title, string? subtitle = null)
    {
        var stack = new StackPanel { Spacing = 7 };
        stack.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, FontSize = 16, FontWeight = FontWeight.SemiBold });
        if (!string.IsNullOrWhiteSpace(subtitle))
            stack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 13,
                Foreground = MutedBrushValue,
                TextWrapping = TextWrapping.Wrap
            });
        var border = new Border
        {
            Padding = new Thickness(20),
            CornerRadius = new CornerRadius(12),
            Child = stack
        };
        border.Classes.Add("dynamic-card");
        border.BorderThickness = new Thickness(1);
        return border;
    }

    private Button ActionButton(string text, Action action, bool primary = false)
    {
        var content = text;
        var danger = text.Contains("Удалить", StringComparison.OrdinalIgnoreCase) || text.Contains("Отменить", StringComparison.OrdinalIgnoreCase);
        if (text.Contains("Удалить", StringComparison.OrdinalIgnoreCase)) content = "🗑";
        else if (text.Contains("Редактировать", StringComparison.OrdinalIgnoreCase)) content = "✎";
        else if (text.Contains("Запустить бой", StringComparison.OrdinalIgnoreCase)) content = "▶";
        else if (text.Contains("Лечить", StringComparison.OrdinalIgnoreCase)) content = "♥";
        else if (text.Contains("Нанести урон", StringComparison.OrdinalIgnoreCase)) content = "⚔";
        else if (text.Contains("Концентрация", StringComparison.OrdinalIgnoreCase)) content = "✦";
        var button = new Button { Content = content, Classes = { danger ? "danger" : primary ? "primary" : "quiet" } };
        ToolTip.SetTip(button, text);
        button.Click += (_, _) => action();
        return button;
    }

    private Grid Label(string text, bool required = false)
    {
        var label = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 3, HorizontalAlignment = HorizontalAlignment.Left };
        label.Children.Add(new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = ThemeBrush("LabelBrush")
        });
        if (required)
            label.Children.Add(new TextBlock
            {
                Text = "*",
                FontSize = 12,
                FontWeight = FontWeight.Bold,
                Foreground = Brush.Parse("#E58C7A")
            });
        if (required) Grid.SetColumn(label.Children[1], 1);
        return label;
    }

    // Перекомпоновка при повороте экрана без пересоздания полей и потери ввода.
    private sealed class FormGrid(int columns = 1) : Grid
    {
        private bool Narrow(double width) => width < 500 && Children.Count > columns;
        protected override Size MeasureOverride(Size availableSize)
        {
            if (!Narrow(availableSize.Width)) return base.MeasureOverride(availableSize);
            return new Size(availableSize.Width, LayoutFields(availableSize.Width, false));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (!Narrow(finalSize.Width)) return base.ArrangeOverride(finalSize);
            LayoutFields(finalSize.Width, true);
            return finalSize;
        }

        private double LayoutFields(double width, bool arrange)
        {
            const double gap = 8;
            double cell = Math.Max(0, (width - gap * (columns - 1)) / columns);
            double y = 0, height = 0;
            int column = 0;
            foreach (var child in Children)
            {
                if (!child.IsVisible) continue;
                if (column == columns) { y += height + gap; column = 0; height = 0; }
                if (!arrange) child.Measure(new Size(cell, double.PositiveInfinity));
                else child.Arrange(new Rect(column * (cell + gap), y, cell, child.DesiredSize.Height));
                height = Math.Max(height, child.DesiredSize.Height);
                column++;
            }
            return y + height;
        }
    }

    private static Grid FieldRow(string widths, params Control[] fields)
    {
        Grid row = widths switch
        {
            "*,*,*,*,*,*" => new FormGrid(3),
            "72,*,*,*" or "*,Auto" or "Auto,*,Auto" or "45,*" => new Grid(),
            _ => new FormGrid()
        };
        row.ColumnDefinitions = new ColumnDefinitions(widths);
        row.ColumnSpacing = 14;
        for (var i = 0; i < fields.Length; i++)
        {
            Grid.SetColumn(fields[i], i);
            row.Children.Add(fields[i]);
        }
        return row;
    }

    private StackPanel Field(string title, Control input, bool required = false)
    {
        var field = new StackPanel { Spacing = 7 };
        field.Children.Add(Label(title, required));

        // Для любого многострочного текстового поля добавляем панель форматирования.
        field.Children.Add(input is TextBox { AcceptsReturn: true } textBox
            ? CreateFormattingEditor(textBox)
            : input);

        return field;
    }

    private TextBox Input(string placeholder, string initialText)
    {
        var input = Input(placeholder);
        input.Text = initialText;
        return input;
    }

    private TextBox Input(string watermark = "", bool multiline = false, string? text = null)
    {
        var input = new TextBox
        {
            Watermark = watermark.Replace("Поиск", "🔍"),
            Text = text ?? "",
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 90 : 42,
            VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center
        };
        return input;
    }

    private ComboBox Select(IEnumerable<string> values, string placeholder)
    {
        var combo = new ComboBox
        {
            ItemsSource = values.ToArray(),
            PlaceholderText = placeholder,
            MinHeight = 42,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        return combo;
    }

    private IBrush MutedBrushValue => ThemeBrush("MutedBrush");

    private TextBlock EditorNote() => new() { Foreground = MutedBrushValue, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };

    private Border Section(string title, string subtitle)
    {
        var content = new StackPanel { Spacing = 14 };
        content.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 12,
            Foreground = ThemeBrush("SubtitleBrush"),
            TextWrapping = TextWrapping.Wrap
        });
        var border = new Border
        {
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Child = content
        };
        border.Classes.Add("dynamic-card");
        return border;
    }

    /// <summary>Заголовок-кнопка, сворачивающая/разворачивающая содержимое.</summary>
    private Control Collapsible(string title, Control content, bool expanded = true, double fontSize = 14)
    {
        var arrow = new TextBlock { FontSize = fontSize, VerticalAlignment = VerticalAlignment.Center, MinWidth = 16 };
        var label = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, FontSize = fontSize, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var headerContent = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        Grid.SetColumn(label, 1);
        headerContent.Children.Add(arrow);
        headerContent.Children.Add(label);
        var header = new Button
        {
            Content = headerContent,
            Classes = { "quiet" },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        void Apply()
        {
            content.IsVisible = expanded;
            arrow.Text = expanded ? "▾" : "▸";
        }
        header.Click += (_, _) => { expanded = !expanded; Apply(); };
        Apply();
        var root = new StackPanel { Spacing = 8 };
        root.Children.Add(header);
        root.Children.Add(content);
        return root;
    }

    /// <summary>Делает весь блок Section сворачиваемым: заголовок остаётся, остальное скрывается.</summary>
    private void MakeSectionCollapsible(Border section)
    {
        var body = (StackPanel)section.Child!;
        if (body.Children.Count < 2) return;
        var titleText = ((TextBlock)body.Children[0]).Text ?? "";
        var rest = new StackPanel { Spacing = 14 };
        foreach (var child in body.Children.Skip(1).ToList())
        {
            body.Children.Remove(child);
            rest.Children.Add(child);
        }
        body.Children.Clear();
        body.Children.Add(Collapsible(titleText, rest, expanded: true, fontSize: 18));
    }

    private static Border CardWithContent(Control content)
    {
        var card = new Border
        {
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Child = content
        };
        card.Classes.Add("dynamic-card");
        return card;
    }
}
