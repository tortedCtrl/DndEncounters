using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private void ShowRaceLibrary()
    {
        var list = NewPage();
        var tabs = ArticleTabs(list, "Все расы", out var open);
        list.Children.Add(Heading("Расы · D&D 2014", "Выберите расу для чтения. Поиск и фильтры сохранятся на первой вкладке."));
        AddCollection(list, RaceFields(OriginCatalog.Books.Races), new(), (race, _) =>
        {
            var button = ActionButton(race.Name, () => open(race, race.Name, back => RaceArticlePage(race, back)));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(18, 14);
            button.Content = FieldRow("2*,3*,Auto",
                new TextBlock { Text = race.Name, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = race.Source, TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("SummaryBrush") },
                new TextBlock { Text = "→", FontSize = 18 });
            return button;
        }, () => Card("Расы не найдены", "Измените запрос или сбросьте фильтры."));
        ShowScreen(tabs, ScreenLevel.Catalog);
    }

    private StackPanel RaceArticlePage(HomebrewRace race, Action back)
    {
        var page = NewPage();
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var scroll = (ScrollViewer)page.Tag!;
        page.Children.Add(ActionButton("← Все расы", back));
        page.Children.Add(Heading(race.Title ?? race.Name, "D&D 2014"));
        var menu = new WrapPanel { ItemSpacing = 6, LineSpacing = 5 };
        var children = new WrapPanel { ItemSpacing = 6, LineSpacing = 5, IsVisible = false };
        var content = new StackPanel { Spacing = 10 };
        var targets = new List<(ArticleBlock Block, Control Target)>();
        var blocks = OriginCatalog.Books.Blocks(race).ToArray();
        bool hasMenu = blocks.Any(b => b.Menu);
        Button Link(string label, Control target, bool primary = false)
        {
            var button = ActionButton(label, () => JumpToArticle(scroll, target), primary);
            button.Padding = new Thickness(9, 4);
            button.MinHeight = 32;
            return button;
        }
        RenderArticle(content, blocks, race.Id.ToString(), (block, control) =>
        {
            if (block.Heading > 0) targets.Add((block, control));
        }, block => block.Heading > 0 && (!hasMenu || block.Menu) ? Link("↑ К разделам", menu) : null);
        var entries = hasMenu ? targets.Where(x => x.Block.Menu).ToList() : targets;
        Button? active = null;
        for (int i = 0; i < entries.Count;)
        {
            var (heading, target) = entries[i++];
            var nested = entries.Skip(i).TakeWhile(x => x.Block.Heading > heading.Heading).ToArray();
            i += nested.Length;
            var link = Link(heading.Text, target, true);
            if (nested.Length == 0) { menu.Children.Add(link); continue; }
            var toggle = new Button { Content = "▾", Classes = { "primary" }, MinHeight = 32, Padding = new Thickness(9, 4) };
            ToolTip.SetTip(toggle, $"Подразделы · {heading.Text}");
            toggle.Click += (_, _) =>
            {
                if (active != null) active.Content = "▾";
                children.Children.Clear();
                children.IsVisible = active != toggle;
                active = children.IsVisible ? toggle : null;
                if (active == null) return;
                toggle.Content = "▴";
                foreach (var (sub, anchor) in nested)
                    children.Children.Add(Link(sub.Text, anchor));
            };
            menu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { link, toggle } });
        }
        if (menu.Children.Count > 0)
        {
            page.Children.Add(menu);
            page.Children.Add(children);
        }
        page.Children.Add(content);
        page.Children.Add(ActionButton("← Все расы", back));
        return page;
    }

    private Control OriginDescription(CharacterOrigin item)
    {
        if (item.Source == null) return CreateFormattedTextBlock(item.DisplayDescription());
        var panel = new StackPanel { Spacing = 9 };
        RenderArticle(panel, OriginCatalog.Books.Blocks(item), item.Id.ToString());
        return panel;
    }

    private void ShowOriginLibrary<T>(string title, CollectionFields<T> fields) where T : CharacterOrigin
    {
        var page = NewPage();
        page.Children.Add(Heading($"{title} · D&D 2014", "Откройте статью для чтения. Выбор доступен при создании и изменении персонажа."));
        AddCollection(page, fields, new(), (item, _) =>
        {
            var section = new Expander
            {
                Header = $"{item.Title}  ·  {item.Source}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            section.Expanding += (_, _) => section.Content ??= OriginDescription(item);
            return section;
        }, () => Card("Ничего не найдено", "Измените запрос или сбросьте фильтры."));
        SetPage(page, ScreenLevel.Catalog);
    }
}
