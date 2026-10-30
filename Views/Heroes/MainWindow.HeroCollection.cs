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

public partial class MainWindow : Window
{
    private void ShowHeroCollection()
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция героев", "Герои, их параметры и единственное изображение."));
        page.Children.Add(ActionButton("Добавить героя", () => ShowHeroEditor(null), primary: true));

        var listPanel = new StackPanel { Spacing = 8 };
        Func<List<Hero>> getHeroes = () => new List<Hero>();

        void Refresh()
        {
            listPanel.Children.Clear();
            var heroes = getHeroes();
            foreach (var hero in heroes)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                var heroBitmap = TryLoadBitmap(hero.ImagePath);
                if (heroBitmap is not null)
                    row.Children.Add(new Image { Source = heroBitmap, Width = 90, Height = 90, Stretch = Stretch.UniformToFill });
                row.Children.Add(new TextBlock
                {
                    Text = $"{hero.Name} · уровень {hero.Level?.ToString() ?? "—"} · хиты {hero.HitPoints?.ToString() ?? "—"} · инициатива {FormatModifier(hero.InitiativeBonus)}",
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Width = 420
                });
                row.Children.Add(ActionButton("Редактировать", () => ShowHeroEditor(hero)));
                row.Children.Add(ActionButton("Удалить", () =>
                {
                    _heroes.Remove(hero);
                    _store.Save("heroes.json", _heroes);
                    Refresh();
                }));
                listPanel.Children.Add(CardWithContent(row));
            }
            if (heroes.Count == 0)
                listPanel.Children.Add(Card("Герои не найдены", _heroes.Count == 0 ? "Создайте первого героя." : "Измените поиск."));
        }

        page.Children.Add(BuildHeroFilters(_heroSort, Refresh, out getHeroes));
        page.Children.Add(listPanel);
        Refresh();
        page.Children.Add(ActionButton("Создать героя", () => ShowHeroEditor(null), primary: true));
        SetPage(page);
    }
}
