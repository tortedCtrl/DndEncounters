using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private void ShowSpellLibrary()
    {
        var page = NewPage();
        page.Children.Add(Heading("Заклинания · D&D 2014", "Все классы · Заговоры и круги 1–9"));
        AddCollection(page, SpellFields(SpellBook2014.Cards), new(), (spell, _) =>
        {
            var (summary, details) = SpellContent(spell);
            return new Expander { Header = summary, Content = details, HorizontalAlignment = HorizontalAlignment.Stretch };
        }, () => Card("Заклинания не найдены", "Измените запрос или сбросьте фильтры."));
        SetPage(page, ScreenLevel.Catalog);
    }

    private void ShowSpellCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция заклинаний", "Homebrew · Раскройте карточку, чтобы прочитать описание или внести изменения."));
        AddCollection(page, SpellFields(_library.Spells), _spellSort,
            (spell, refresh) => SpellCard(spell, spell.Id == selected, refresh),
            () => _library.Spells.Count == 0
                ? Card("Коллекция пока пуста", "Создайте своё первое заклинание.")
                : Card("Заклинания не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать заклинание", () => ShowSpellEditor(null), primary: true), spacing: 10);
        SetPage(page, ScreenLevel.Catalog);
    }

    private Control SpellCard(HomebrewSpell spell, bool expanded, Action refresh)
    {
        var (summary, details) = SpellContent(spell);
        return HomebrewCard(summary, details, expanded, "заклинание",
            () => ShowSpellEditor(spell), () => _library.DeleteSpell(spell), refresh);
    }

    private void ShowSpellDetails(LibrarySpell spell) => ShowSpellWindow(spell.Name,
        new SelectableTextBlock { Text = spell.Name, FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });

    private void ShowSpellDetails(MonsterSpell selection, EncounterMember? actor = null)
    {
        var spell = _library.AllSpells.FirstOrDefault(s => s.Id == selection.Id);
        var body = new StackPanel { Spacing = 16 };
        if (spell != null)
        {
            var (summary, details) = SpellContent(spell);
            body.Children.Add(summary);
            if (spell.Name != selection.Name || spell.Level != selection.Level)
                body.Children.Add(new SelectableTextBlock
                {
                    Text = $"При выборе сохранено «{selection.Name}» ({SpellLevel(selection.Level)}). " +
                        "Показана текущая версия из библиотеки.", TextWrapping = TextWrapping.Wrap
                });
            AddBattleSpell(body,spell,actor);
            body.Children.Add(details);
        }
        else
        {
            body.Children.Add(new SelectableTextBlock { Text = selection.Name, FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            body.Children.Add(new SelectableTextBlock
            {
                Text = $"{SpellLevel(selection.Level)}. В текущей библиотеке нет этой карточки. " +
                    "При выборе сохранены только название и уровень заклинания.", TextWrapping = TextWrapping.Wrap
            });
        }
        ShowSpellWindow(spell?.Name ?? selection.Name, body, modal: actor != null);
    }

    private async void ShowSpellWindow(string name, Control body, Window? owner = null, Action? closed = null, bool modal = false)
    {
        var dialog = new AppDialog()
        {
            Title = name, Width = 600, Height = double.NaN,
            MaxHeight = Bounds.Height * 0.85,
            MinWidth = 320, MinHeight = 220,
            Background = ThemeBrush("CardBrush"), Foreground = ThemeBrush("TextBrush"), FontFamily = FontFamily
        };
        body.Margin = new Thickness(22);
        var close = ActionButton("Закрыть", () => dialog.Close());
        close.IsCancel = true;
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.Margin = new Thickness(16);
        Grid.SetRow(close, 1);
        dialog.Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Children = { new ScrollViewer { Content = body }, close }
        };
        dialog.Opened += (_, _) => close.Focus();
#if !MOBILE
        if (!modal && owner == null && closed == null)
        {
            var main = (Window)TopLevel.GetTopLevel(this)!;
            dialog.SizeToContent = SizeToContent.Height;
            var previous = main.OwnedWindows.OfType<AppDialog>()
                .LastOrDefault(card => card.WindowState != WindowState.Minimized);
            dialog.Show(main);
            if (previous != null && main.Screens.ScreenFromWindow(main) is { } screen)
            {
                var area = screen.WorkingArea;
                var step = (int)Math.Round(36 * screen.Scaling);
                var x = previous.Position.X + step;
                var y = previous.Position.Y + step;
                if (x < area.X || x + dialog.Bounds.Width * screen.Scaling > area.Right) x = area.X;
                if (y < area.Y || y + dialog.Bounds.Height * screen.Scaling > area.Bottom) y = area.Y;
                dialog.Position = new PixelPoint(x, y);
            }
            return;
        }
#endif
        await dialog.ShowDialog(this, owner);
        closed?.Invoke();
    }

    private (StackPanel Summary, StackPanel Details) SpellContent(HomebrewSpell spell)
    {
        var summary = new StackPanel { Spacing = 4 };
        summary.Children.Add(new SelectableTextBlock
        {
            Text = spell.EnglishName.Length == 0 ? spell.Name : $"{spell.Name} [{spell.EnglishName}]", FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap
        });
        var tags = new List<string> { SpellLevel(spell.Level), spell.School };
        if (spell.Edition is int edition) tags.Add($"D&D {edition}");
        if (spell.Ritual) tags.Add("Ритуал");
        if (spell.Concentration) tags.Add("Концентрация");
        summary.Children.Add(new SelectableTextBlock
        {
            Text = string.Join(" · ", tags), Foreground = ThemeBrush("SummaryBrush"), TextWrapping = TextWrapping.Wrap
        });
        var details = new StackPanel { Spacing = 10 };
        void Add(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                details.Children.Add(new SelectableTextBlock { Text = $"{label} · {value}", TextWrapping = TextWrapping.Wrap });
        }
        Add("Классы и подклассы", spell.Classes);
        Add("Расширенный список TCE", spell.OptionalClasses);
        Add("Источник", spell.Source);
        Add("Карточка dnd.su", spell.SourceUrl);
        Add("Время накладывания", spell.CastingTime);
        Add("Дистанция", spell.Range);
        Add("Длительность", spell.Duration);
        var components = new List<string>();
        if (spell.Verbal) components.Add("В");
        if (spell.Somatic) components.Add("С");
        if (spell.Materials is { } materials)
            components.Add($"М ({materials}{(spell.ConsumesMaterials ? ", расходуются" : "")})");
        Add("Компоненты", components.Count == 0 ? "Нет" : string.Join(", ", components));
        Add("Цель", spell.Target);
        if (spell.Targeting is {} rules) Add("Выбор целей",TargetSummary(rules));
        foreach (var entry in spell.Measures) Add(entry.Key, entry.Value.ToString());
        Add("Область действия", spell.Area);
        Add("Атака или спасбросок", spell.AttackOrSave);
        if (spell.Roll is { } roll) details.Children.Add(SpellRollButton(roll));
        foreach (var table in spell.Tables ?? [])
        {
            if (table.Rows.Count == 0) continue;
            details.Children.Add(Card(ArtifactRules.Caption(table), ArtifactRules.Table(table)));
            if (table.Mode == ArtifactMode.Dice && table.Rows[^1].Through is > 0 and < int.MaxValue)
                details.Children.Add(ActionButton("Бросить · " + table.Name, () =>
                {
                    int result = Random.Shared.Next(1, table.Rows[^1].Through + 1);
                    var row = table.Rows.First(r => r.Through >= result);
                    ShowToast(new TextBlock { Text = $"Выпало {result} · " + ArtifactRules.Table(table with
                        { Rows = [row with { Through = 1 }] }), TextWrapping = TextWrapping.Wrap });
                }));
        }
        Add(spell.Roll == null ? "Урон или лечение" : "Пояснение", spell.DamageOrHealing);
        details.Children.Add(CreateFormattedTextBlock(spell.DisplayDescription()));
        foreach (var g in spell.Growth) Add("Усиление", g.Describe());
        if (!string.IsNullOrWhiteSpace(spell.AtHigherLevels))
            details.Children.Add(LabeledDescription("На более высоких уровнях", spell.AtHigherLevels));

        return (summary, details);
    }
}
