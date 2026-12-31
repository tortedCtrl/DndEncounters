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
        toolbar.Children.Add(Tool("Состояние", () => InsertCondition(input)));
        toolbar.Children.Add(Tool("Заклинание", () => InsertSpellReference(input)));
        toolbar.Children.Add(Tool("Попадание", () => InsertDescriptionRoll(input, true)));
        toolbar.Children.Add(Tool("Урон / лечение", () => InsertDescriptionRoll(input, false)));

        toolbar.Children.Add(Tool("Перезарядка", () => InsertDescriptionRoll(input, false, true)));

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

    private async void InsertSpellReference(TextBox input)
    {
        int start = Math.Min(input.SelectionStart,input.SelectionEnd);
        int end = Math.Max(input.SelectionStart,input.SelectionEnd);
        var picker = new StackPanel { Margin = new Thickness(16), Spacing = 8 };
        var dialog = new AppDialog { Title = "Вставить заклинание", Width = 620, Content = picker,
            Background = ThemeBrush("CardBrush"), Foreground = ThemeBrush("TextBrush") };
        AddCollection(picker,SpellFields(_library.AllSpells),new(),(spell,_) =>
            ActionButton($"{spell.Name} · {SpellLevel(spell.Level)}",() =>
            {
                var markup = $"{{spell:{spell.Id}}}{spell.Name}{{/spell}}";
                input.SelectionStart = start;
                input.SelectionEnd = end;
                input.SelectedText = markup;
                input.CaretIndex = start + markup.Length;
                dialog.Close();
            }),() => Card("Заклинания не найдены."),maxListHeight:320);
        picker.Children.Add(ActionButton("Отмена",() => dialog.Close()));
        await dialog.ShowDialog(this);
        input.Focus();
    }

    private async void InsertDescriptionRoll(TextBox input, bool attack, bool recharge = false)
    {
        var start = Math.Min(input.SelectionStart, input.SelectionEnd);
        var end = Math.Max(input.SelectionStart, input.SelectionEnd);
        var dialog = new AppDialog
        {
            Title = recharge ? "Перезарядка" : attack ? "Бросок атаки" : "Бросок урона", Width = 440,
            Background = ThemeBrush("CardBrush"), Foreground = ThemeBrush("TextBrush"), FontFamily = FontFamily
        };
        var example = attack ? "+4" : "1к4+2";
        var field = Input(example, text: start == end ? example : input.SelectedText);
        var preview = EditorNote();
        var kind = Select(DamageTypes.All.Select(x => x.Name).Prepend("Лечение").Prepend("Урон без типа"),"Тип урона или лечение");
        kind.SelectedIndex = 0;
        kind.IsVisible = !attack && !recharge;
        DescriptionRoll? current = null;
        var insert = ActionButton("Вставить", () =>
        {
            if (current == null) return;
            input.SelectionStart = start;
            input.SelectionEnd = end;
            var markup = current.Markup();
            input.SelectedText = markup;
            input.CaretIndex = start + markup.Length;
            dialog.Close();
        }, true);
        void Refresh()
        {
            current = DescriptionRoll.FromInput(attack, field.Text ?? "");
            if (current != null && kind.SelectedIndex > 0)
                current = current with { Roll = kind.SelectedIndex == 1 ? current.Roll with { Kind = SpellRollKind.Healing } :
                    current.Roll with { DamageType = DamageTypes.All[kind.SelectedIndex-2].Type } };
            insert.IsEnabled = current != null;
            preview.Text = current?.Markup().Replace("**", "") ?? (attack
                ? "Введите целое число, например +4 или -2."
                : $"От 1 до {SpellRoll.MaxDice} костей. Виды костей — {string.Join(", ", SpellRoll.Sides)}.");
        }
        Control settings;
        if (recharge)
        {
            var die = Select(SpellRoll.Sides.Select(n => $"к{n}"), "Кость");
            var threshold = Select([], "От");
            void UpdateChance()
            {
                if (die.SelectedIndex < 0) return;
                current = DescriptionRoll.Recharge(SpellRoll.Sides[die.SelectedIndex], threshold.SelectedIndex + 1);
                insert.IsEnabled = current != null;
                preview.Text = current == null ? "" : $"{current.Markup().Trim('*')} · шанс {current.Chance * 100:0.#}%";
            }
            die.SelectionChanged += (_, _) =>
            {
                if (die.SelectedIndex < 0) return;
                var sides = SpellRoll.Sides[die.SelectedIndex];
                threshold.ItemsSource = Enumerable.Range(1, sides).Select(n => n == sides ? $"{n}" : $"{n}–{sides}").ToArray();
                threshold.SelectedIndex = sides - 2;
                UpdateChance();
            };
            threshold.SelectionChanged += (_, _) => UpdateChance();
            die.SelectedIndex = Array.IndexOf(SpellRoll.Sides, 6);
            settings = FieldRow("*,*", Field("Кость", die), Field("Успех при выпадении", threshold));
        }
        else
        {
            kind.SelectionChanged += (_,_) => Refresh();
            field.TextChanged += (_, _) => Refresh();
            Refresh();
            settings = Field(attack ? "Модификатор попадания (+4 или -2)" : "Урон (1к4+2, 2к6-1 или 3к8)", field);
            dialog.Opened += (_, _) => { field.Focus(); field.SelectAll(); };
        }
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18), Spacing = 12,
            Children =
            {
                settings,kind,
                preview, new WrapPanel { ItemSpacing = 8, Children = { insert, ActionButton("Отмена", () => dialog.Close()) } }
            }
        };
        await dialog.ShowDialog(this);
        input.Focus();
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

    private TextBlock FormattedLines(string text, TextBlock? destination = null)
    {
        var block = destination ?? new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 21
        };
        
        block.Inlines ??= new InlineCollection();
        
        var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');

        var links = new Dictionary<Run,MonsterSpell>();
        var conditions = new Dictionary<Run,ConditionAction>();
        var rolls = new Dictionary<Run,DescriptionRoll>();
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

            if (weight == FontWeight.Bold && ConditionAction.Parse(value) is {} condition)
            {
                conditions[run] = condition;
                underline = true;
            }
            else if (weight == FontWeight.Bold && DescriptionRoll.Parse(value) is { } roll)
            {
                rolls[run] = roll;
                underline = true;
            }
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

                if (value.AsSpan(i).StartsWith("{spell:") && i+44 <= value.Length && value[i+43] == '}' &&
                    Guid.TryParse(value.AsSpan(i+7,36),out var id))
                {
                    int close = value.IndexOf("{/spell}",i+44,StringComparison.Ordinal);
                    if (close > i+44)
                    {
                        AddRun(value[plainStart..i],weight,style,underline,fontSize);
                        var name = value[(i+44)..close];
                        var link = new Run { Text = name, TextDecorations = TextDecorations.Underline, FontStyle = FontStyle.Italic };
                        links[link] = new MonsterSpell(id,name,_library.AllSpells.FirstOrDefault(x => x.Id == id)?.Level ?? 0);
                        block.Inlines.Add(link);
                        i = plainStart = close+8;
                        continue;
                    }
                }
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

        if (rolls.Count + links.Count + conditions.Count > 0) EnableDescriptionRolls(block, rolls, links, conditions);
        return block;
    }

    private void EnableDescriptionRolls(TextBlock block, Dictionary<Run, DescriptionRoll> rolls, Dictionary<Run,MonsterSpell> links, Dictionary<Run,ConditionAction> conditions)
    {
        block.Background ??= Brushes.Transparent;
        Run? hovered = null;
        var normalCursor = block.Cursor;
        var hand = new Cursor(StandardCursorType.Hand);
        Run? At(Point point)
        {
            int start = 0;
            foreach (var inline in block.Inlines!)
            {
                if (inline is Run run)
                {
                    var length = run.Text?.Length ?? 0;
                    if ((rolls.ContainsKey(run) || links.ContainsKey(run) || conditions.ContainsKey(run)) && block.TextLayout.HitTestTextRange(start, length).Any(r => r.Contains(point)))
                        return run;
                    start += length;
                }
                else start += inline is LineBreak ? Environment.NewLine.Length : 1;
            }
            return null;
        }

        void Highlight(Run? run)
        {
            if (hovered == run) return;
            hovered?.ClearValue(TextElement.BackgroundProperty);
            hovered = run;
            if (run != null) run.Background = Brush.Parse("#66D7A54E");
            block.Cursor = run == null ? normalCursor : hand;
        }

        block.AddHandler(PointerMovedEvent, (_, e) => Highlight(At(e.GetPosition(block))),
            Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        block.PointerExited += (_, _) => Highlight(null);
        block.AddHandler(TappedEvent, (_, e) =>
        {
            if (block is SelectableTextBlock selected && selected.SelectionStart != selected.SelectionEnd) return;
            if (At(e.GetPosition(block)) is not { } run) return;
            e.Handled = true;
            if (links.TryGetValue(run,out var spell)) { ShowSpellDetails(spell,Actor(block)); return; }
            if (conditions.TryGetValue(run,out var action)) { ApplyConditionLink(Actor(block),action); return; }
            var roll = rolls[run];
            if (roll.Threshold == null && ApplyBattleRoll(Actor(block),roll.Roll,roll.Attack)) return;
            var title = roll.Roll.Kind == SpellRollKind.Healing ? "Лечение" : roll.Threshold != null ? run.Text : roll.Attack ? "Бросок атаки" : "Урон";
            ShowRoll(roll.Roll, $"{title} · {SelfEffects.AmountText(roll.Roll.Amount)}", null, roll);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }
}
