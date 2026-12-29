using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DndEncounters;

/// <summary>Creates print-ready A4 monster statblocks in a two-column layout.</summary>
public static class MonsterPdfExporter
{
    static MonsterPdfExporter() => QuestPDF.Settings.License = LicenseType.Community;

    private const float BasePdfFontSize = 7.4f;
    private const float BaseUiFontSize = 14f;

    public static void Export(IReadOnlyList<Monster> monsters, string path, bool includeImages, bool includeDescription = true,
        Func<string, string>? resolveImage = null)
    {
        if (monsters.Count == 0) throw new ArgumentException("Выберите хотя бы одного монстра.", nameof(monsters));
        string? ImageFor(Monster monster) => includeImages ? GetSelectedImagePath(monster, resolveImage) : null;

        // Each page holds at most two complete statblocks. ShowEntire keeps a block
        // together rather than letting a page break cut it in half; Shrink is a last
        // resort for unusually long blocks.
        Document.Create(document =>
        {
            for (var start = 0; start < monsters.Count; start += 2)
            {
                var left = monsters[start];
                var right = start + 1 < monsters.Count ? monsters[start + 1] : null;
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginHorizontal(25);
                    page.MarginVertical(27);
                    page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(7.4f).FontColor("#242424"));
                    page.Content().Row(row =>
                    {
                        row.Spacing(13);
                        row.RelativeItem().ScaleToFit().Element(c => ComposeMonster(c, left, ImageFor(left), includeDescription));
                        row.RelativeItem().ScaleToFit().Element(c =>
                        {
                            if (right is not null) ComposeMonster(c, right, ImageFor(right), includeDescription);
                        });
                    });
                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.DefaultTextStyle(x => x.FontSize(7));
                        text.Span("D&D Encounters  ·  ");
                        text.CurrentPageNumber();
                        text.Span(" / ");
                        text.TotalPages();
                    });
                });
            }
        }).GeneratePdf(path);
    }

    private static void ComposeMonster(IContainer container, Monster m, string? imagePath, bool includeDescription)
    {
        container.Border(1).BorderColor("#C8B48B").Padding(7).Column(c =>
        {
            c.Spacing(2);
            c.Item().Text(m.Name).FontSize(14).Bold().FontColor("#7D2925");
            c.Item().Text($"{Val(m.Size)} {Val(m.Type)}, {Val(m.Alignment)}").Italic().FontSize(7.5f);

            if (imagePath is not null)
                c.Item().AlignCenter().MaxHeight(100).MaxWidth(240).Image(imagePath).FitArea();

            c.Item().PaddingVertical(1).LineHorizontal(1.2f).LineColor("#A33A2B");
            c.Item().Text(t => { t.Span("Класс доспеха ").Bold(); t.Span(m.ArmorClass?.ToString() ?? "—"); if (!string.IsNullOrWhiteSpace(m.ArmorType)) t.Span($" ({m.ArmorType})"); });
            c.Item().Text(t => { t.Span("Хиты ").Bold(); t.Span(m.AverageHitPoints?.ToString() ?? m.EffectiveHitPoints.ToString()); if (m.HitDiceCount is not null) t.Span($" ({m.HitDiceCount}{m.HitDie}{FormatModifier(m.HitPointModifier)})"); });
            c.Item().Text(t =>
            {
                t.Span("Скорость ").Bold();
                AddFormattedText(t, Val(m.Speed));

                t.Span("   ");
                t.Span("Инициатива ").Bold();
                t.Span(Signed(m.EffectiveInitiativeBonus));
            });
            c.Item().PaddingVertical(2).Background("#F2E8D5").Padding(3).Row(row =>
            {
                foreach (var ability in new[] { "Сила", "Ловкость", "Телосложение", "Интеллект", "Мудрость", "Харизма" })
                {
                    var score = m.Abilities.TryGetValue(ability, out var value) ? value : 10;
                    row.RelativeItem().AlignCenter().Column(a =>
                    {
                        a.Item().AlignCenter().Text(ability switch { "Телосложение" => "ТЕЛ", "Интеллект" => "ИНТ", "Мудрость" => "МДР", "Харизма" => "ХАР", "Сила" => "СИЛ", _ => "ЛОВ" }).Bold().FontSize(6.3f);
                        a.Item().AlignCenter().Text(score.ToString()).Bold();
                        a.Item().AlignCenter().Text($"({Signed(MonsterRules.AbilityModifier(score))})").FontSize(6.3f);
                    });
                }
            });
            AddIf(c, "Спасброски", string.Join(", ", m.SavingThrows));
            AddIf(c, "Навыки", string.Join(", ", m.Skills));
            AddIf(c, "Уязвимость к урону", m.Vulnerabilities);
            AddIf(c, "Сопротивление урону", m.Resistances);
            AddIf(c, "Иммунитет к урону", m.DamageImmunities);
            AddIf(c, "Иммунитет к состояниям", m.ConditionImmunities);
            AddIf(c, "Чувства", string.Join(", ", new[] { m.Senses, m.PassivePerception is null ? "" : $"пассивное Восприятие {m.PassivePerception}" }.Where(x => !string.IsNullOrWhiteSpace(x))));
            AddIf(c, "Языки", m.Languages);
            c.Item().Text(t => { t.Span("Опасность ").Bold(); t.Span($"{m.ChallengeRating} ({MonsterRules.ExperienceFor(m.ChallengeRating):N0} опыта)"); });
            AddSection(c, "Особенности", MonsterTraits(m));
            AddSection(c, "Действия", m.Actions);
            AddSection(c, "Бонусные действия", m.BonusActions);
            AddSection(c, "Реакции", m.Reactions);
            AddSection(c, "Легендарные действия", m.LegendaryActions);
            AddSection(c, "Логово", m.Lair);
            if (includeDescription)
                AddSection(c, "Описание", m.Description);
        });
    }

    private static string? GetSelectedImagePath(Monster m, Func<string, string>? resolveImage)
    {
        if (m.ImagePaths is null || m.ImagePaths.Count == 0) return null;
        var index = m.SelectedImageIndex ?? 0;
        var selected = index >= 0 && index < m.ImagePaths.Count ? m.ImagePaths[index] : null;
        // Fall back to the first existing image if the selected image is unavailable.
        resolveImage ??= path => path;
        if (!string.IsNullOrWhiteSpace(selected) && File.Exists(resolveImage(selected))) return resolveImage(selected);
        return m.ImagePaths.Select(resolveImage).FirstOrDefault(File.Exists);
    }

    private static void AddIf(
        ColumnDescriptor c,
        string label,
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        c.Item().Text(t =>
        {
            t.Span(label + ": ").Bold();
            AddFormattedText(t, value.Trim());
        });
    }


    private static void AddSection(
        ColumnDescriptor c,
        string title,
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        c.Item()
            .PaddingTop(3)
            .PaddingBottom(1)
            .Text(title.ToUpperInvariant())
            .Bold()
            .FontSize(8)
            .FontColor("#7D2925");

        var start = 0;
        foreach (var table in TextTable.Find(value))
        {
            AddLines(c, value[start..table.Start]);
            c.Item().PaddingVertical(2).Table(grid =>
            {
                var columns = table.Rows[0].Length;
                grid.ColumnsDefinition(layout =>
                {
                    for (var col = 0; col < columns; col++)
                        layout.RelativeColumn(columns == 2 && col == 1 ? 3 : 1);
                });
                for (var row = 0; row < table.Rows.Count; row++)
                    foreach (var cell in table.Rows[row])
                    {
                        var box = grid.Cell().Border(0.35f).BorderColor("#BBB5AA");
                        if (row == 0) box = box.Background("#ECEAE3");
                        box.Padding(1.5f).Text(t => AddFormattedText(t, cell));
                    }
            });
            start = table.End;
        }
        AddLines(c, value[start..]);
    }

    private static void AddLines(ColumnDescriptor c, string value)
    {
        foreach (var rawLine in value.Replace("\r\n", "\n").Split('\n'))
        {
            // Хвостовые пробелы убираем, а ведущие (отступы) сохраняем.
            var line = rawLine.TrimEnd();
            if (line.Trim().Length == 0)
                continue;

            // Ширина отступа в пробелах (табуляция = 4 пробела).
            var indentSpaces = 0;
            var pos = 0;
            while (pos < line.Length && (line[pos] == ' ' || line[pos] == '\t'))
            {
                indentSpaces += line[pos] == '\t' ? 4 : 1;
                pos++;
            }
            line = line[pos..];

            // Маркеры списка "- " / "* " заменяем на "• " (как в приложении),
            // в том числе у вложенных пунктов с отступом.
            var isListItem = line.StartsWith("- ", StringComparison.Ordinal) ||
                             line.StartsWith("* ", StringComparison.Ordinal);
            if (isListItem)
                line = line[2..].TrimStart();

            var indent = indentSpaces * 2.2f;
            var text = line;

            c.Item().PaddingLeft(indent).Row(row =>
            {
                if (isListItem)
                    row.AutoItem().PaddingRight(2).Text("•");
                row.RelativeItem().Text(t => AddFormattedText(t, text));
            });
        }
    }


    private static string Val(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;
    private static string Signed(int value) => value >= 0 ? $"+{value}" : value.ToString();
    private static string FormatModifier(int? value) => value is null or 0 ? "" : value > 0 ? $" + {value}" : $" - {Math.Abs(value.Value)}";




private static void AddFormattedText(
    QuestPDF.Fluent.TextDescriptor text,
    string source)
{
    ParseFormattedText(
        text,
        source ?? "",
        bold: false,
        italic: false,
        underline: false,
        fontSize: null);
}

    private static void ParseFormattedText(
        QuestPDF.Fluent.TextDescriptor text,
        string source,
        bool bold,
        bool italic,
        bool underline,
        float? fontSize)
    {
        if (string.IsNullOrEmpty(source))
            return;

        var i = 0;

        while (i < source.Length)
        {
            // Размер шрифта: {size:24}текст{/size}
            if (source[i] == '{')
            {
                var sizeMatch = System.Text.RegularExpressions.Regex.Match(
                    source.Substring(i),
                    @"^\{size:(\d{1,3})\}");

                if (sizeMatch.Success)
                {
                    var contentStart = i + sizeMatch.Length;
                    var close = source.IndexOf("{/size}", contentStart, StringComparison.Ordinal);

                    if (close >= 0)
                    {
                        // В приложении размеры заданы для базового шрифта 14,
                        // в PDF базовый шрифт 7.4 — масштабируем пропорционально.
                        var uiSize = Math.Clamp(int.Parse(sizeMatch.Groups[1].Value), 8, 48);
                        var pdfSize = uiSize * BasePdfFontSize / BaseUiFontSize;

                        ParseFormattedText(
                            text,
                            source.Substring(contentStart, close - contentStart),
                            bold,
                            italic,
                            underline,
                            pdfSize);

                        i = close + "{/size}".Length;
                        continue;
                    }
                }
            }

            string? marker = null;
            var nextBold = bold;
            var nextItalic = italic;
            var nextUnderline = underline;

            // Проверяем длинные маркеры раньше коротких.
            if (source.AsSpan(i).StartsWith("***"))
            {
                marker = "***";
                nextBold = !bold;
                nextItalic = !italic;
            }
            else if (source.AsSpan(i).StartsWith("___"))
            {
                marker = "___";
                nextBold = !bold;
                nextItalic = !italic;
                nextUnderline = !underline;
            }
            else if (source.AsSpan(i).StartsWith("**"))
            {
                marker = "**";
                nextBold = !bold;
            }
            else if (source.AsSpan(i).StartsWith("__"))
            {
                marker = "__";
                nextUnderline = !underline;
            }
            else if (source[i] == '*')
            {
                marker = "*";
                nextItalic = !italic;
            }
            else if (source[i] == '_')
            {
                marker = "_";
                nextItalic = !italic;
            }

            if (marker == null)
            {
                var next = i + 1;

                while (next < source.Length &&
                    source[next] != '*' &&
                    source[next] != '_' &&
                    source[next] != '{')
                {
                    next++;
                }

                var span = text.Span(source.Substring(i, next - i));

                if (bold) span.Bold();
                if (italic) span.Italic();
                if (underline) span.Underline();
                if (fontSize.HasValue) span.FontSize(fontSize.Value);

                i = next;
                continue;
            }

            var closing = source.IndexOf(
                marker,
                i + marker.Length,
                StringComparison.Ordinal);

            if (closing < 0)
            {
                var span = text.Span(marker);

                if (bold) span.Bold();
                if (italic) span.Italic();
                if (underline) span.Underline();
                if (fontSize.HasValue) span.FontSize(fontSize.Value);
                i += marker.Length;
                continue;
            }

            var inner = source.Substring(
                i + marker.Length,
                closing - i - marker.Length);

            ParseFormattedText(
                text,
                inner,
                nextBold,
                nextItalic,
                nextUnderline,
                fontSize);

            i = closing + marker.Length;
        }
    }
}
