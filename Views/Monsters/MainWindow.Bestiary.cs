using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    internal static CollectionFields<Monster> BestiaryFields(IEnumerable<Monster> cards)
    {
        var fields = MonsterFields(cards);
        fields.Search(m => m.EnglishName);
        fields.Text("Источник", m => m.Source, search:true, pickerLabel:"Все источники");
        fields.Text("Местность", m => m.Habitat, separator:',');
        fields.Flag("Заклинатель","Заклинатели","Без заклинаний",m => m.Spellcasting != null);
        return fields;
    }

    private void ShowBestiary()
    {
        var page = NewPage();
        var cards = Bestiary2014.Cards;
        page.Children.Add(Heading("Бестиарий · D&D 2014", $"Статблоков в библиотеке · {cards.Count}"));
        AddCollection(page, BestiaryFields(cards), new(), (monster, _) =>
        {
            var title = new StackPanel { Spacing = 3 };
            title.Children.Add(new TextBlock
            {
                Text = $"{monster.Name} · ПО {monster.ChallengeRating}",
                TextWrapping = TextWrapping.Wrap, FontSize = 18, FontWeight = FontWeight.SemiBold
            });
            title.Children.Add(new TextBlock
            {
                Text = $"{monster.EnglishName} · {monster.Type} · {monster.Source}",
                TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("SummaryBrush")
            });
            var row = new Expander
            {
                Header = title, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            row.Expanding += (_, _) =>
            {
                if (row.Content != null) return;
                var body = new StackPanel { Spacing = 12 };
                body.Children.Add(ActionButton("Создать на основе", () => ShowMonsterEditor(CloneMonster(monster))));
                body.Children.Add(MonsterDetailsView(monster));
                body.Children.Add(new SelectableTextBlock { Text = monster.SourceUrl, TextWrapping = TextWrapping.Wrap });
                row.Content = body;
            };
            return row;
        }, () => Card("Монстры не найдены", "Измените запрос или сбросьте фильтры."), batchSize: 80);
        SetPage(page, ScreenLevel.Catalog);
    }
}
