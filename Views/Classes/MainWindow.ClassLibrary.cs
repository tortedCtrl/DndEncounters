using Avalonia.Controls.Documents;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private readonly SortState _libraryClassSort = new();

    private void ShowClassLibrary()
    {
        var list = NewPage();
        var tabs = ArticleTabs(list, "Все классы", out var open);
        list.Children.Add(Heading("Классы · D&D 2014",
            "Выберите класс, чтобы открыть его на отдельной вкладке. Поиск и фильтры сохранятся."));
        if (ClassCatalog.Warnings.Count > 0)
            list.Children.Add(Card("Часть файлов не удалось прочитать", "Использованы встроенные копии — " + string.Join(", ", ClassCatalog.Warnings)));
        AddCollection(list, LibraryClassFields(), _libraryClassSort, (profile, _) =>
        {
            var article = ClassCatalog.Articles.Single(a => a.Profile == profile);
            var button = ActionButton(profile.Name, () => open(article, profile.Name, back => ClassArticlePage(article, back)));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(18, 14);
            var note = EditorNote();
            note.Text = $"к{profile.HitDie}   ·   {MagicLabels[(int)profile.Magic]}" +
                (profile.CastingAbility.Length > 0 ? $"   ·   {profile.CastingAbility}" : "") +
                $"   ·   Подкласс на {profile.SubclassLevels[0]}-м уровне";
            button.Content = FieldRow("160,*,Auto",
                new TextBlock { Text = profile.Name, FontSize = 17, FontWeight = FontWeight.SemiBold }, note,
                new TextBlock { Text = "→", FontSize = 18 });
            return button;
        }, () => Card("Классы не найдены", "Измените запрос или сбросьте фильтры."));
        ShowScreen(tabs, ScreenLevel.Catalog);
    }

    private StackPanel ClassArticlePage(ClassArticle article, Action back, string backLabel = "← Все классы")
    {
        var profile = article.Profile;
        var page = NewPage();
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var scroll = (ScrollViewer)page.Tag!;
        HyperlinkButton SourceLink(string text, string anchor = "") => new()
        {
            Content = text + " на dnd.su ↗",
            NavigateUri = new Uri($"https://5e14.dnd.su/class/{article.DndSuPath}/" +
                (anchor.Length == 0 ? "" : "#" + anchor))
        };
        var links = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        links.Children.Add(ActionButton(backLabel, back));
        links.Children.Add(SourceLink("Открыть"));
        switch (profile.Name)
        {
            case "Воин": links.Children.Add(SourceLink("Приёмы", "maneuvers")); break;
            case "Колдун": links.Children.Add(SourceLink("Воззвания", "invocations")); break;
            case "Изобретатель": links.Children.Add(SourceLink("Инфузии", "infusions")); break;
        }
        page.Children.Add(links);
        page.Children.Add(Heading(profile.Name, "D&D 2014"));
        var navigation = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        page.Children.Insert(2, navigation);
        void Jump(Control target) => JumpToArticle(scroll, target);

        ArticleSection SectionTitle(string title)
        {
            var target = new ArticleSection(ClassParagraph(title), 1, null);
            page.Children.Add(target);
            navigation.Children.Add(ActionButton(title, () => Jump(target)));
            return target;
        }

        var targets = new Dictionary<string, Control>();
        var subclassAnchor = article.Links[profile.SubclassLevels[0] - 1]
            .First(link => profile.SubclassLevels.All(n => article.Links[n - 1].Any(x => x.Anchor == link.Anchor))).Anchor;
        var previews = new List<TextBlock>();
        Button? returnPoint = null;
        Control? FeatureLinks(int level)
        {
            var links = new StackPanel { Spacing = 3 };
            foreach (var feature in article.Links[level - 1])
            {
                var caption = feature.Name + (feature.Optional ? " · TCE" : "");
                var button = new Button
                {
                    Content = new TextBlock
                    {
                        Text = caption, TextWrapping = TextWrapping.Wrap, TextDecorations = TextDecorations.Underline,
                        Foreground = ThemeBrush("TextBrush"), FontWeight = FontWeight.Normal
                    },
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Padding = new Thickness(0, 2), MinHeight = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                Avalonia.Automation.AutomationProperties.SetName(button, $"{level}-й уровень · {caption}");
                button.Click += (_, _) =>
                {
                    returnPoint = button;
                    if (feature.Anchor == subclassAnchor)
                    {
                        for (var i = 0; i < previews.Count; i++)
                            previews[i].Text = $"{level}-й уровень · {article.Subclasses[i].Features[level]}";
                    }
                    Jump(targets[feature.Anchor]);
                };
                links.Children.Add(button);
            }
            return links.Children.Count == 0 ? null : links;
        }

        var table = SectionTitle("Развитие");
        var key = EditorNote();
        key.Text = "Нажмите на умение для перехода к описанию. БМ — бонус мастерства." +
            (article.Features.Values.SelectMany(f => f).Any(f => f.Optional)
                ? " TCE — необязательные правила из «Котла Таши»." : "") +
            (profile.Magic == ClassMagic.None ? "" :
            profile.Magic == ClassMagic.Pact ? " Заг. — заговоры. Закл. — известные заклинания." :
            " Закл. — известные или подготовленные заклинания. Числа обозначают круги ячеек." +
            (profile.Magic == ClassMagic.Half ? "" : " Заг. — заговоры."));
        table.Body.Children.Add(key);
        table.Body.Children.Add(ProgressionTable(article.Progression(), profile.Magic, profile, article.ResourceColumns, FeatureLinks));

        Button BackToTable()
        {
            var button = ActionButton("↑ К таблице", () => Jump((Control?)returnPoint ?? table));
            button.Padding = new Thickness(8, 3);
            button.MinHeight = 24;
            return button;
        }

        var featureAnchors = article.Links.SelectMany(row => row).Select(x => x.Anchor).ToHashSet();
        RenderArticle(page, article.Blocks, article.DndSuPath, (block, control) =>
        {
            if (block.Rows != null) targets.TryAdd("tables", control);
            if (block.Anchor != null) targets[block.Anchor] = control;
        }, block => block.Anchor != null && featureAnchors.Contains(block.Anchor) ? BackToTable() : null);
        navigation.Children.Add(ActionButton("Умения", () => Jump(targets[article.Links[0][0].Anchor])));
        if (targets.TryGetValue("tables", out var firstTable))
            navigation.Children.Add(ActionButton("Таблицы", () => Jump(firstTable)));
        var subclasses = SectionTitle("Подклассы");
        targets[subclassAnchor] = subclasses;
        subclasses.Body.Children.Add(FieldRow("*,Auto", LabeledDescription(article.Subclass,
            $"Уровни {string.Join(", ", profile.SubclassLevels)}. Раскройте подкласс для просмотра всех его уровней."), BackToTable()));
        foreach (var sub in article.Subclasses)
        {
            var preview = EditorNote();
            previews.Add(preview);
            preview.Text = $"{profile.SubclassLevels[0]}-й уровень · {sub.Features[profile.SubclassLevels[0]]}";
            var header = new StackPanel { Spacing = 5, Children =
            {
                new TextBlock { Text = sub.Name, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = sub.Source, FontSize = 12, TextWrapping = TextWrapping.Wrap }, preview
            } };
            var body = new StackPanel { Spacing = 10 };
            body.Children.Add(SourceLink(sub.Anchor == "origin.wild-magic"
                ? "Полное описание и таблица к100" : "Полное описание", sub.Anchor));
            var expander = new Expander
            {
                Header = header, Content = body, Classes = { "dynamic-card" },
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            expander.Expanding += (_, _) =>
            {
                if (body.Children.Count == 1) RenderArticle(body, sub.Blocks, article.DndSuPath);
            };
            subclasses.Body.Children.Add(expander);
        }
        page.Children.Add(Collapsible("Об источниках", CreateFormattedTextBlock(
            "D&D 2014 · dnd.su\n\n" + article.Attribution), false));
        page.Children.Add(ActionButton(backLabel, back));
        return page;
    }

    private TextBlock ClassParagraph(string value, bool markdown = false)
    {
        var paragraph = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap };
        var start = 0;
        foreach (Match match in Regex.Matches(value, @"⟦([0-9]+)\|([^⟧]+)⟧"))
        {
            FormattedLines(value[start..match.Index], paragraph);
            var label = match.Groups[2].Value;
            if (ClassCatalog.Spells.TryGetValue(match.Groups[1].Value, out var spell))
            {
                var link = new Button
                {
                    Content = new TextBlock { Text = label, TextDecorations = TextDecorations.Underline,
                        TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("TextBrush"), MaxWidth = 350 },
                    Padding = new Thickness(0), MinHeight = 0, BorderThickness = new Thickness(0),
                    Background = Brushes.Transparent
                };
                Avalonia.Automation.AutomationProperties.SetName(link, spell.Name);
                if (SpellBook2014.ByNumber.TryGetValue(int.Parse(match.Groups[1].Value), out var card))
                    link.Click += (_, _) => ShowSpellDetails(new MonsterSpell(card.Id, card.Name, card.Level));
                else link.Click += (_, _) => ShowSpellDetails(spell);
                paragraph.Inlines!.Add(new InlineUIContainer { Child = link });
            }
            else paragraph.Inlines!.Add(new Run(label));
            start = match.Index + match.Length;
        }
        if (start == 0 && !markdown) paragraph.Text = value;
        else FormattedLines(value[start..], paragraph);
        return paragraph;
    }
}
