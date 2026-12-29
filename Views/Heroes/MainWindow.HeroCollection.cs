using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow : Window
{
    private void ShowHeroCollection()
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция героев", "Листы персонажей и быстрые карточки для боя."));
        page.Children.Add(ActionButton("Добавить героя", () => ShowHeroEditor(null), primary: true));

        page.Children.Add(ActionButton("Быстрая карточка", () => ShowQuickHeroEditor(null)));
        if (_library.Drafts.Count > 0)
        {
            page.Children.Add(Heading("Черновики", "Можно продолжить с сохранённого шага."));
            AddCollection(page, HeroFields(_library.Drafts), new(), (draft, _) =>
                CardWithContent(HeroRow(ActionButton($"{(string.IsNullOrWhiteSpace(draft.Name) ? "Без имени" : draft.Name)} · продолжить с шага {DraftStep(draft.Sheet) + 1}",
                    () => ShowHeroEditor(draft)), ConfirmHeroAction("Удалить черновик", () =>
                    {
                        if (WriteDraft(draft, true)) ShowHeroCollection();
                    }))), () => Card("Черновики не найдены"));
            page.Children.Add(Heading("Готовые герои", "Доступны для энкаунтеров."));
        }
        AddCollection(page, HeroFields(_heroes), _heroSort, BuildHeroCollectionCard,
            () => Card("Герои не найдены", _heroes.Count == 0 ? "Создайте первого героя." : "Измените поиск или фильтры."));
        page.Children.Add(ActionButton("Создать героя", () => ShowHeroEditor(null), primary: true));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }

    private Control BuildHeroCollectionCard(Hero hero, Action refresh)
    {
        var row = new WrapPanel();
        var heroBitmap = TryLoadBitmap(hero.ImagePath);
        if (heroBitmap is not null)
            row.Children.Add(new Image { Source = heroBitmap, Width = 90, Height = 90, Stretch = Stretch.UniformToFill });
        row.Children.Add(new TextBlock
        {
            Text = $"{hero.Name} · уровень {hero.Level?.ToString() ?? "—"} · макс. хиты {hero.MaxHitPoints?.ToString() ?? "—"} · инициатива {FormatModifier(hero.InitiativeBonus)}",
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Width = 320, Margin = new Avalonia.Thickness(8)
        });
        if (hero.Sheet != null)
            row.Children.Add(ActionButton("Открыть лист", () => ShowSheet(hero), true));
        else row.Children.Add(ActionButton("Дополнить до листа", () => ShowHeroEditor(hero)));
        if (hero.Sheet == null) row.Children.Add(ActionButton("Редактировать", () => ShowQuickHeroEditor(hero)));
        row.Children.Add(ConfirmHeroAction("Удалить героя", () =>
        {
            if (!TrySaveHeroes(_heroes.Where(item => item != hero).ToList(), hero.Id)) return;
            _heroes.Remove(hero);
            refresh();
        }));
        return CardWithContent(row);
    }
}
