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
    private Control CreateFormattingEditor(TextBox input)
    {
        var editor = new StackPanel { Spacing = 6 };
        var toolbar = new WrapPanel
        {
            ItemSpacing = 5, LineSpacing = 5
        };

        Button Tool(string caption, Action action)
        {
            var button = new Button
            {
                Content = caption,
                Padding = new Thickness(9, 5),
                MinHeight = 30,
                Focusable = false
            };

            button.Click += (_, _) => action();
            return button;
        }

        toolbar.Children.Add(Tool("𝐁", () => WrapTextSelection(input, "**", "**")));
        toolbar.Children.Add(Tool("𝑰", () => WrapTextSelection(input, "*", "*")));
        toolbar.Children.Add(Tool("U̲", () => WrapTextSelection(input, "__", "__")));

        var fontSize = Select(["12", "14", "16", "18", "20", "24", "28", "32"], "Т");
        fontSize.SelectedItem = "16";
        fontSize.MinWidth = 90;
        toolbar.Children.Add(fontSize);
        toolbar.Children.Add(Tool("✓", () =>
        {
            var selectedSize = fontSize.SelectedItem?.ToString();
            if (selectedSize is not null)
                WrapTextSelection(input, $"{{size:{selectedSize}}}", "{/size}");
        }));
        toolbar.Children.Add(Tool("☷", () => PrefixSelectedLines(input, "- ")));
        var table = Tool("Таблица", () => EditTable(input));
        ToolTip.SetTip(table, "Вставить таблицу или изменить таблицу под курсором");
        toolbar.Children.Add(table);

        input.KeyDown += (_, e) =>
        {
            if (e.KeyModifiers != KeyModifiers.Control)
                return;

            switch (e.Key)
            {
                case Key.B:
                    WrapTextSelection(input, "**", "**");
                    e.Handled = true;
                    break;
                case Key.I:
                    WrapTextSelection(input, "*", "*");
                    e.Handled = true;
                    break;
                case Key.U:
                    WrapTextSelection(input, "__", "__");
                    e.Handled = true;
                    break;
            }
        };

        editor.Children.Add(toolbar);
        editor.Children.Add(input);
        return editor;
    }

    private static void WrapTextSelection(TextBox input, string prefix, string suffix)
    {
        var text = input.Text ?? "";

        var start = Math.Clamp(input.SelectionStart, 0, text.Length);
        var end = Math.Clamp(input.SelectionEnd, 0, text.Length);

        if (end < start)
            (start, end) = (end, start);

        // Если текст не выделен, ничего не меняем.
        if (start == end)
            return;

        var selected = text.Substring(start, end - start);
        var replacement = prefix + selected + suffix;

        input.Text = text.Remove(start, end - start)
                        .Insert(start, replacement);

        // Оставляем выделенным исходный текст внутри маркеров.
        input.SelectionStart = start + prefix.Length;
        input.SelectionEnd = start + prefix.Length + selected.Length;

        input.Focus();
    }

    private static void PrefixSelectedLines(TextBox input, string prefix)
    {
        var text = input.Text ?? "";
        var start = Math.Clamp(input.SelectionStart, 0, text.Length);
        var end = Math.Clamp(input.SelectionEnd, 0, text.Length);

        var lineStart = start == 0 ? 0 : text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
        var lineEnd = end >= text.Length ? text.Length : text.IndexOf('\n', end);
        if (lineEnd < 0)
            lineEnd = text.Length;

        var selectedLines = text.Substring(lineStart, lineEnd - lineStart);
        var prefixed = string.Join(Environment.NewLine,
            selectedLines.Split('\n').Select(line => prefix + line.TrimEnd('\r')));
        input.Text = text.Remove(lineStart, lineEnd - lineStart).Insert(lineStart, prefixed);
        input.SelectionStart = lineStart + prefixed.Length;
        input.SelectionEnd = input.SelectionStart;
        input.Focus();
    }

    private Control LabeledDescription(string label, string value) =>
        CreateFormattedTextBlock($"**{label}.**" + (value.StartsWith('|') ? "\n" : " ") + value);

    private Control CreateFormattedTextBlock(string? text)
    {
        text ??= "";
        var tables = TextTable.Find(text).ToList();
        if (tables.Count == 0) return FormattedLines(text);
        var panel = new StackPanel { Spacing = 8 };
        var start = 0;
        foreach (var table in tables)
        {
            AddText(text[start..table.Start]);
            panel.Children.Add(DisplayTable(table.Rows));
            start = table.End;
        }
        AddText(text[start..]);
        return panel;

        void AddText(string part)
        {
            if (!string.IsNullOrWhiteSpace(part)) panel.Children.Add(FormattedLines(part.Trim('\r', '\n')));
        }
    }

    private static TextBlock FormattedLines(string text, TextBlock? destination = null)
    {
        var block = destination ?? new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 21
        };
        
        block.Inlines ??= new InlineCollection();
        
        var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');

        void AddRun(
            string value,
            FontWeight weight,
            FontStyle style,
            bool underline,
            double? fontSize)
        {
            if (value.Length == 0)
                return;

            var run = new Run { Text = value };

            run.FontWeight = weight;
            run.FontStyle = style;

            if (underline)
                run.TextDecorations = TextDecorations.Underline;

            if (fontSize.HasValue)
                run.FontSize = fontSize.Value;

            block.Inlines.Add(run);
        }

        void Parse(
            string value,
            FontWeight weight,
            FontStyle style,
            bool underline,
            double? fontSize)
        {
            int i = 0;
            int plainStart = 0;

            while (i < value.Length)
            {
                string? marker = null;

                var nextWeight = weight;
                var nextStyle = style;
                var nextUnderline = underline;
                var nextSize = fontSize;

                // Размер шрифта: {size:24}текст{/size}
                if (value.AsSpan(i).StartsWith("{size:"))
                {
                    var sizeMatch = Regex.Match(
                        value[i..],
                        @"^\{size:(\d{1,3})\}");

                    if (sizeMatch.Success)
                    {
                        int contentStart = i + sizeMatch.Length;

                        int close = value.IndexOf(
                            "{/size}",
                            contentStart,
                            StringComparison.Ordinal);

                        if (close >= 0)
                        {
                            AddRun(
                                value[plainStart..i],
                                weight,
                                style,
                                underline,
                                fontSize);

                            if (int.TryParse(
                                sizeMatch.Groups[1].Value,
                                out int parsedSize))
                            {
                                nextSize = Math.Clamp(parsedSize, 8, 48);
                            }

                            Parse(
                                value[contentStart..close],
                                weight,
                                style,
                                underline,
                                nextSize);

                            i = close + "{/size}".Length;
                            plainStart = i;
                            continue;
                        }
                    }
                }

                // Сначала проверяем самые длинные маркеры.
                if (value.AsSpan(i).StartsWith("***"))
                {
                    marker = "***";
                    nextWeight = FontWeight.Bold;
                    nextStyle = FontStyle.Italic;
                }
                else if (value.AsSpan(i).StartsWith("~~"))
                {
                    marker = "~~";
                    nextUnderline = true;
                }
                else if (value.AsSpan(i).StartsWith("__"))
                {
                    marker = "__";
                    nextUnderline = true;
                }
                else if (value.AsSpan(i).StartsWith("**"))
                {
                    marker = "**";
                    nextWeight = FontWeight.Bold;
                }
                else if (value[i] == '*')
                {
                    marker = "*";
                    nextStyle = FontStyle.Italic;
                }

                if (marker == null)
                {
                    i++;
                    continue;
                }

                int contentStartMarker = i + marker.Length;

                int markerClose = value.IndexOf(
                    marker,
                    contentStartMarker,
                    StringComparison.Ordinal);

                if (markerClose < 0)
                {
                    i += marker.Length;
                    continue;
                }

                AddRun(
                    value[plainStart..i],
                    weight,
                    style,
                    underline,
                    fontSize);

                Parse(
                    value[contentStartMarker..markerClose],
                    nextWeight,
                    nextStyle,
                    nextUnderline,
                    nextSize);

                i = markerClose + marker.Length;
                plainStart = i;
            }

            AddRun(
                value[plainStart..],
                weight,
                style,
                underline,
                fontSize);
        }

        foreach (var line in lines)
        {
            if (block.Inlines.Count > 0 && destination == null)
                block.Inlines.Add(new LineBreak());

            bool lineStart = destination == null || block.Inlines.Count == 0;
            // Ведущие пробелы (отступы) сохраняем, а маркеры списка ищем после них.
            var indentLength = line.TakeWhile(ch => ch == ' ' || ch == '\t').Count();
            var leadingWhitespace = line[..indentLength].Replace("\t", "    ");
            var lineBody = line[indentLength..];

            // Автоматическое выделение характеристик статблока монстра.
            var formattedLine = destination != null ? lineBody : Regex.Replace(
                lineBody,
                @"^(Класс доспеха|Хиты|Скорость|Спасброски|Навыки|Уязвимость к урону|Сопротивление урону|Иммунитет к урону|Иммунитет к состоянию|Чувства|Языки|Бонус мастерства|Инициатива|Среда обитания|Опасность|Характеристики|Сил|Лов|Тел|Инт|Мдр|Хар)(?=\s|:)",
                "**$1**");

            // Автоматическое выделение числовых модификаторов.
            formattedLine = destination != null ? formattedLine : Regex.Replace(
                formattedLine,
                @"(?<![\w*])([+-]\d+)(?![\w*])",
                "**$1**");

            // Преобразование маркеров списка в символ •.
            bool isListItem =
                lineStart && (formattedLine.StartsWith("- ", StringComparison.Ordinal) ||
                formattedLine.StartsWith("* ", StringComparison.Ordinal));

            if (leadingWhitespace.Length > 0)
                block.Inlines.Add(new Run { Text = leadingWhitespace });

            if (isListItem)
            {
                block.Inlines.Add(new Run { Text = "• " });
                formattedLine = formattedLine[2..].TrimStart();
            }

            Parse(
                formattedLine,
                FontWeight.Normal,
                FontStyle.Normal,
                false,
                null);
        }

        return block;
    }
}
