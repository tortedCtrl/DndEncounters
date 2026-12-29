using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Control ProgressionEditor(ClassLevel[] original, Func<ClassProfile> profile, Func<ClassMagic> magic,
        bool subclass, out Func<ClassLevel[]> read, out Action refresh)
    {
        var levels = original.ToArray();
        var current = subclass ? profile().SubclassLevels.FirstOrDefault(1) : 1;
        var body = new StackPanel { Spacing = 10 };
        var buttons = new Avalonia.Controls.Primitives.UniformGrid { Columns = 10, Rows = 2 };
        var hint = EditorNote();
        var error = new TextBlock { Foreground = Brush.Parse("#D87562"), TextWrapping = TextWrapping.Wrap };
        var features = Input("Названия через запятую");
        var resources = Input("Например, 3 ярости или 2к6 урона");
        var cantrips = Input("Число");
        var spells = Input("Число или формула подготовки");
        var description = Input("Опишите умения, варианты выбора и условия использования", multiline: true);
        var slots = Enumerable.Range(1, 9).Select(_ => Input()).ToArray();
        var slotRow = FieldRow(string.Join(",", slots.Select(_ => "*")),
            slots.Select((box, i) => Field($"{i + 1}", box)).ToArray());
        var overview = new ContentControl();
        var summary = new Expander
        {
            Header = "Таблица развития · все уровни", Content = overview,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
        };
        foreach (var box in slots.Append(features).Append(resources).Append(cantrips).Append(spells))
            box.TextChanging += (_, _) => summary.IsExpanded = false;

        int? Number(TextBox input, string label)
        {
            if (OriginText(input).Length == 0) return null;
            if (int.TryParse(input.Text, out var n) && n >= 0) return n;
            throw new ArgumentException($"Уровень {current}, {label} — введите целое число от нуля или оставьте поле пустым.");
        }
        void Capture()
        {
            levels[current - 1] = levels[current - 1] with
            {
                Features = OriginText(features), Description = OriginText(description), Resources = OriginText(resources),
                Cantrips = Number(cantrips, "заговоры"), Spells = OriginText(spells),
                Slots = slots.Select((box, i) => Number(box, $"ячейки {i + 1}-го круга")).ToArray()
            };
            error.Text = "";
        }
        void Update()
        {
            var p = profile();
            var counts = ClassRules2014.Slots(magic(), current);
            var (suggestedCantrips, suggestedSpells) = ClassRules2014.SpellHints(p, magic(), current);
            cantrips.Watermark = suggestedCantrips ?? "Число";
            spells.Watermark = suggestedSpells ?? "Число или формула подготовки";
            for (var i = 0; i < slots.Length; i++) slots[i].Watermark = counts[i].ToString();
            var advice = ClassRules2014.Hint(p, current, magic());
            hint.Text = $"{current}-й уровень · Бонус мастерства +{ClassRules2014.Proficiency(current)}" +
                (advice.Length > 0 ? $" · {advice}" : "") +
                (counts.Sum() > 0 ? $" · Ячеек всего по образцу — {counts.Sum()}" : " · По образцу ячеек нет") +
                (magic() == ClassMagic.Pact ? " · Восстановление после короткого или продолжительного отдыха" : "");
            for (var n = 1; n <= 20; n++)
            {
                var button = (Button)buttons.Children[n - 1];
                button.Content = $"{n}" + (levels[n - 1].HasContent ? " •" : "");
                button.Classes.Set("primary", n == current);
                button.Classes.Set("quiet", n != current);
                button.FontWeight = p.SubclassLevels.Contains(n) ? FontWeight.Bold : FontWeight.Normal;
                ToolTip.SetTip(button, $"{n}-й уровень · +{ClassRules2014.Proficiency(n)}  {ClassRules2014.Hint(p, n, magic())}");
            }
            if (summary.IsExpanded) overview.Content = ProgressionTable(levels, magic(), p);
        }
        void Load(int level)
        {
            current = level;
            var data = levels[level - 1];
            features.Text = data.Features;
            description.Text = data.Description;
            resources.Text = data.Resources;
            cantrips.Text = data.Cantrips?.ToString() ?? "";
            spells.Text = data.Spells;
            for (var i = 0; i < slots.Length; i++) slots[i].Text = data.Slots[i]?.ToString() ?? "";
            Update();
        }
        foreach (var level in Enumerable.Range(1, 20))
        {
            var button = ActionButton(level.ToString(), () =>
            {
                try { Capture(); Load(level); }
                catch (ArgumentException ex) { error.Text = ex.Message; }
            });
            button.Margin = new Thickness(2);
            button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            button.Padding = new Thickness(6, 5);
            buttons.Children.Add(button);
        }
        summary.Expanding += (_, _) =>
        {
            try { Capture(); overview.Content = ProgressionTable(levels, magic(), profile()); }
            catch (ArgumentException ex) { overview.Content = new TextBlock { Text = ex.Message }; }
        };
        body.Children.Add(new TextBlock
        {
            Text = "Выберите уровень. Жирным отмечены уровни подкласса, точкой — заполненные. Подсказки не добавляют умения автоматически.",
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(buttons);
        body.Children.Add(hint);
        body.Children.Add(FieldRow("*,*", Field("Умения уровня", features), Field("Ресурсы и их значения", resources)));
        body.Children.Add(Field("Описание умений", description));
        body.Children.Add(FieldRow("*,2*", Field("Заговоры", cantrips), Field("Известные или подготовленные заклинания", spells)));
        body.Children.Add(Field("Ячейки по кругам · пусто — по образцу, 0 — нет", slotRow));
        body.Children.Add(error);
        body.Children.Add(summary);
        Load(current);
        refresh = Update;
        read = () => { Capture(); return levels; };
        return body;
    }

    private Control ProgressionTable(ClassLevel[] levels, ClassMagic magic, ClassProfile? hints = null,
        ClassResourceColumn[]? resources = null, Func<int, Control?>? featureLinks = null)
    {
        string[] titles = resources?.Select(column => column.Title).ToArray() ?? ["Ресурсы"];
        var pact = resources != null && magic == ClassMagic.Pact;
        string[] slotTitles = pact ? ["Ячейки заклинаний", "Уровень ячеек"] : ["1", "2", "3", "4", "5", "6", "7", "8", "9"];
        List<string[]> rows = [["Ур.", "БМ", "Умения", .. titles, "Заг.", "Закл.", .. slotTitles]];
        for (var n = 1; n <= levels.Length; n++)
        {
            var row = levels[n - 1];
            var features = row.Features;
            if (hints != null && string.IsNullOrWhiteSpace(features)) features = ClassRules2014.Hint(hints, n, magic);
            var (cantrips, spells) = hints == null ? (null, null) : ClassRules2014.SpellHints(hints, magic, n);
            var counts = row.Counts(magic, n);
            if (pact) counts = [counts.Sum(), Array.FindLastIndex(counts, count => count > 0) + 1];
            rows.Add([n.ToString(), $"+{ClassRules2014.Proficiency(n)}", features,
                .. resources?.Select(column => column.Values[n - 1]) ?? [row.Resources],
                row.Cantrips?.ToString() ?? cantrips ?? "", string.IsNullOrWhiteSpace(row.Spells) ? spells ?? "" : row.Spells,
                .. counts.Select(count => count == 0 ? "—" : count.ToString())]);
        }
        // В конструкторе доступны все круги для ручной правки. В справочнике скрываем пустые столбцы.
        string[] widths = ["38", "39", "2.4*", .. titles.Select(_ => "1.2*"), "48", "1*",
            .. slotTitles.Select(_ => pact ? "1.2*" : "28")];
        if (resources != null)
        {
            var columns = Enumerable.Range(0, widths.Length).Where(i => i < 3 + titles.Length ||
                rows.Skip(1).Any(row => row[i] is not ("" or "—" or "0"))).ToArray();
            rows = rows.Select(row => columns.Select(i => row[i]).ToArray()).ToList();
            widths = columns.Select(i => widths[i]).ToArray();
        }
        return DisplayTable(rows, string.Join(",", widths),
            (row, column) => row > 0 && column == 2 ? featureLinks?.Invoke(row) : null);
    }
}
