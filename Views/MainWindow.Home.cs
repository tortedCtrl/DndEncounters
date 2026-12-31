using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed record HomeCard(string Name, string Label, string Text, string? Picture, Func<Control> Details, Action? Navigate = null);
    private readonly HashSet<string> _recentCards = new(StringComparer.OrdinalIgnoreCase);
    private int _homeLayout = -1;

    private IEnumerable<HomeCard> PersonalCards()
    {
        foreach (var m in _monsters)
            yield return new(m.Name, $"Монстр  ·  Опасность {m.ChallengeRating}", m.Description,
                m.ImagePaths.ElementAtOrDefault(m.SelectedImageIndex ?? 0) ?? m.ImagePaths.FirstOrDefault(),
                () => MonsterDetailsView(m));
        foreach (var h in _heroes)
            yield return new(h.Name, $"Персонаж  ·  Уровень {h.Level?.ToString() ?? "—"}", $"Максимум хитов {h.MaxHitPoints?.ToString() ?? "—"}  ·  Инициатива {FormatModifier(h.InitiativeBonus)}",
                h.ImagePath, () => HeroPreviewDetails(h), () => { if (h.Sheet != null) ShowSheet(h); else ShowQuickHeroEditor(h); });
        foreach (var item in _library.MagicItems)
            yield return ItemPreview(item);
        foreach (var item in _library.Equipment)
            yield return ItemPreview(item);
        foreach (var spell in _library.Spells)
            yield return SpellPreview(spell);
    }

    private HomeCard ItemPreview(HomebrewItem item) => new(item.Name,
        item is HomebrewMagicItem ? "Магический предмет" : "Снаряжение", item.Description, item.ImagePath,
        () => FullPreview(item.Name, ItemContent(item, false)));

    private HomeCard SpellPreview(HomebrewSpell spell) => new(spell.Name, $"Заклинание  ·  {SpellLevel(spell.Level)}",
        spell.Description, null, () => FullPreview(spell.Name, SpellContent(spell)));

    private static Control FullPreview(string name, (StackPanel Summary, StackPanel Details) content)
    {
        if (content.Summary.Children.FirstOrDefault() is TextBlock heading && heading.Text == name)
            content.Summary.Children.Remove(heading);
        return new StackPanel { Spacing = 16, Children = { content.Summary, content.Details } };
    }

    private Control HeroPreviewDetails(Hero hero)
    {
        var lines = new List<string> { $"Максимум хитов {hero.MaxHitPoints?.ToString() ?? "—"}  ·  Инициатива {FormatModifier(hero.InitiativeBonus)}" };
        if (hero.Sheet is { } sheet)
        {
            void Add(string label, IEnumerable<string> values)
            {
                var text = string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)));
                if (text.Length > 0) lines.Add($"{label} · {text}");
            }
            Add("Классы", sheet.Classes.Select(c => $"{c.Name} {c.Level} {c.Subclass}".Trim()));
            Add("Происхождение", [sheet.Race?.Name ?? "", sheet.Background?.Name ?? ""]);
            Add("Навыки", sheet.Skills);
            Add("Черты", sheet.Feats.Select(f => f.Name));
            Add("Снаряжение", sheet.Gear.Select(g => $"{g.Item.Name} × {g.Quantity}"));
            Add("Заклинания", sheet.Spells.Select(spell => spell.Name));
        }
        return new SelectableTextBlock { Text = string.Join(Environment.NewLine, lines), TextWrapping = TextWrapping.Wrap };
    }

    private HomeCard[] PickHomeCards(int count)
    {
        var pool = PersonalCards().Where(c => !string.IsNullOrWhiteSpace(c.Name)).ToList();
        var personal = pool.Count;
        if (pool.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(n => !_recentCards.Contains(n)) < count)
        {
            pool.AddRange(SpellBook2014.Cards.OrderBy(_ => Random.Shared.Next()).Take(14).Select(SpellPreview));
            pool.AddRange(MagicItems2014.Cards.OrderBy(_ => Random.Shared.Next()).Take(14).Select(ItemPreview));
        }
        var picks = pool.Select((card,i) => (card, own: i < personal))
            .OrderBy(x => _recentCards.Contains(x.card.Name))
            .ThenByDescending(x => x.own)
            .ThenByDescending(x => !string.IsNullOrWhiteSpace(x.card.Picture))
            .ThenByDescending(x => x.card.Name.Length <= 34 && x.card.Text.Length <= 280)
            .ThenBy(_ => Random.Shared.Next())
            .Select(x => x.card).DistinctBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Take(count).ToArray();
        _recentCards.Clear();
        foreach (var card in picks) _recentCards.Add(card.Name);
        return picks;
    }

    private void AddHomeCards(StackPanel page)
    {
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var grid = new Grid { RowDefinitions = new("Auto,Auto"), ColumnSpacing = 32 };

        page.Children.Add(grid);
        var layouts = new (int Left, int Right, string Widths, bool Center)[]
        {
            (1, 2, "11*,9*", true), (2, 1, "9*,11*", true),
            (1, 2, "11*,9*", false), (2, 1, "9*,11*", false),
            (1, 2, "*,*", true), (2, 1, "*,*", true),
            (1, 1, "*,*", false), (1, 1, "11*,9*", false),
            (2, 2, "*,*", false), (2, 2, "9*,11*", false)
        };

        void Arrange()
        {
            if (grid.Children.Count != 2) return;
            var layout = layouts[_homeLayout];
            bool narrow = page.Bounds.Width < 730;
            grid.ColumnDefinitions = new(narrow ? "*" : layout.Widths);
            grid.RowSpacing = narrow ? 24 : 0;
            Grid.SetColumn(grid.Children[1], narrow ? 0 : 1);
            Grid.SetRow(grid.Children[1], narrow ? 1 : 0);
            foreach (var column in grid.Children)
                column.VerticalAlignment = !narrow && layout.Center && column is Border
                    ? VerticalAlignment.Center : VerticalAlignment.Top;
        }

        static Control Column(ReadOnlySpan<Control> cards)
        {
            if (cards.Length == 1) return cards[0];
            var stack = new StackPanel { Spacing = 24 };
            foreach (var card in cards) stack.Children.Add(card);
            return stack;
        }

        page.AttachedToVisualTree += (_, _) =>
        {
            _homeLayout = _homeLayout < 0 ? Random.Shared.Next(layouts.Length)
                : (_homeLayout + Random.Shared.Next(1, layouts.Length)) % layouts.Length;
            var layout = layouts[_homeLayout];
            grid.Children.Clear();
            var cards = PickHomeCards(layout.Left + layout.Right)
                .Select((card, i) => HomePreview(card, (i < layout.Left ? layout.Left : layout.Right) == 1))
                .ToArray();
            if (cards.Length < 2) return;
            int split = Math.Min(layout.Left, cards.Length - 1);
            var left = Column(cards.AsSpan(0, split));
            grid.Children.Add(left);
            grid.Children.Add(Column(cards.AsSpan(split)));
            Arrange();
            foreach (var card in cards)
            {
                card.Opacity = 0;
                card.RenderTransform = new TranslateTransform(0, 14);
            }
            const double durationMs = 3200;
            const int staggerMs = 120;
            long? start = null;
            DispatcherTimer.Run(() =>
            {
                if (!grid.IsAttachedToVisualTree() || grid.Children.Count == 0 || grid.Children[0] != left) return false;
                start ??= Environment.TickCount64;
                long elapsed = Environment.TickCount64 - start.Value;
                for (int i = 0; i < cards.Length; i++)
                {
                    double t = Math.Clamp((elapsed - i * staggerMs) / durationMs, 0, 1);
                    double remaining = (1 + Math.Cos(Math.PI * t)) / 2;
                    cards[i].Opacity = 1 - remaining;
                    ((TranslateTransform)cards[i].RenderTransform!).Y = 14 * remaining;
                }
                return elapsed < durationMs + (cards.Length - 1) * staggerMs;
            }, TimeSpan.FromMilliseconds(16));
        };
        page.SizeChanged += (_, e) => { if (e.WidthChanged) Arrange(); };
    }

    private Control HomePreview(HomeCard card, bool large)
    {
        var body = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        SelectableTextBlock Link(string text, int size, int lines)
        {
            var label = new SelectableTextBlock { Text = text, FontSize = size, MaxLines = lines,
                TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                Cursor = new Cursor(StandardCursorType.Hand) };
            return label;
        }
        var tag = Link(card.Label, 14, 2);
        tag.Foreground = ThemeBrush("SheetAccent");
        var open = new Button { Content = "↗", Classes = { "quiet" } };
        ToolTip.SetTip(open, "Открыть карточку");
        Grid.SetColumn(open, 1);
        tag.VerticalAlignment = VerticalAlignment.Center;
        body.Children.Add(new Grid { ColumnDefinitions = new("*,Auto"), Children = { tag, open } });
        if (!string.IsNullOrWhiteSpace(card.Picture) && TryLoadBitmap(card.Picture) is { } bitmap)
        {
            var image = new Image { Source = bitmap, Height = large ? 190 : 124, Stretch = Stretch.Uniform };

            image.DetachedFromVisualTree += (_, _) => bitmap.Dispose();
            body.Children.Add(image);
        }
        var title = Link(card.Name, large ? 26 : 21, 2);
        title.FontWeight = FontWeight.Bold;
        body.Children.Add(title);
        var preview = Link(card.Text.Trim(), 16, large ? 8 : 4);
        preview.IsVisible = preview.Text?.Length > 0;
        body.Children.Add(preview);
        var details = new Border { IsVisible = false };
        body.Children.Add(details);
        var frame = new Border { Background = ThemeBrush("CardBrush"), BorderBrush = ThemeBrush("BorderBrush"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(20),
            MinHeight = large ? 310 : 225, Child = body, ClipToBounds = true };
        bool expanded = false;
        int animation = 0;
        bool Inline() => large && frame.Parent is Grid layout && layout.ColumnDefinitions.Count == 2;
        void UpdateButton()
        {
            open.Content = expanded ? "▴" : Inline() ? "▾" : "↗";
            ToolTip.SetTip(open, expanded ? "Свернуть" : Inline() ? "Развернуть" : "Открыть карточку");
        }
        frame.SizeChanged += (_, _) => UpdateButton();
        frame.Tapped += (_, e) =>
        {
            if (e.Source is not Visual source || source.GetSelfAndVisualAncestors().Any(v =>
                v is Button || v == details || v is SelectableTextBlock text && text.SelectionStart != text.SelectionEnd)) return;
            Activate();
            e.Handled = true;
        };
        void Activate()
        {
            if (!expanded && !Inline())
            {
                if (card.Navigate != null) card.Navigate();
                else ShowSpellWindow(card.Name, card.Details());
                return;
            }
            double from = frame.Bounds.Height;
            expanded = !expanded;
            if (expanded && details.Child == null)
            {
                var panel = new StackPanel { Spacing = 12, Children = { card.Details() } };
                if (card.Navigate != null) panel.Children.Add(ActionButton("Открыть персонажа", card.Navigate));
                details.Child = panel;
            }
            UpdateButton();
            details.IsVisible = expanded;
            preview.IsVisible = !expanded && preview.Text?.Length > 0;
            title.MaxLines = expanded ? 0 : 2;
            body.Measure(new Size(body.Bounds.Width, double.PositiveInfinity));
            double to = Math.Max(frame.MinHeight, body.DesiredSize.Height + frame.Padding.Top + frame.Padding.Bottom
                + frame.BorderThickness.Top + frame.BorderThickness.Bottom);
            frame.Height = from;
            body.VerticalAlignment = VerticalAlignment.Top;
            int current = ++animation;
            var start = Environment.TickCount64;
            DispatcherTimer.Run(() =>
            {
                if (current != animation || !frame.IsAttachedToVisualTree()) return false;
                double t = Math.Min(1, (Environment.TickCount64 - start) / 420d);
                frame.Height = from + (to - from) * (1 - Math.Cos(Math.PI * t)) / 2;
                details.Opacity = t;
                if (t < 1) return true;
                frame.Height = double.NaN;
                body.VerticalAlignment = VerticalAlignment.Center;
                return false;
            }, TimeSpan.FromMilliseconds(16));
        }
        open.Click += (_, _) => Activate();
        return frame;
    }
}
