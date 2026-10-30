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
    private sealed class SortState { public bool Reverse; }

    private readonly SortState _monsterSort = new();
    private readonly SortState _heroSort = new();
    private readonly SortState _editorMonsterSort = new();
    private readonly SortState _combatMonsterSort = new();
    private readonly SortState _combatHeroSort = new();

    // Кнопка прямого/обратного порядка сортировки: только символ, состояние видно по цвету и подсказке.
    private Button SortToggle(SortState state, Action onChanged)
    {
        var button = new Button
        {
            Content = "⇅",
            MinWidth = 46,
            Height = 42,
            Padding = new Thickness(10, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };

        void Refresh()
        {
            var wanted = state.Reverse ? "primary" : "quiet";
            var other = state.Reverse ? "quiet" : "primary";
            button.Classes.Remove(other);
            if (!button.Classes.Contains(wanted))
                button.Classes.Add(wanted);
            ToolTip.SetTip(button, state.Reverse ? "Обратный порядок" : "Прямой порядок");
        }

        Refresh();
        button.Click += (_, _) =>
        {
            state.Reverse = !state.Reverse;
            Refresh();
            onChanged();
        };
        return button;
    }

    // Фильтры и сортировка монстров. Любое изменение сразу вызывает onChanged.
    private Control BuildMonsterFilters(SortState sortState, Action onChanged, out Func<List<Monster>> getMonsters,
        string? search = null, string? typeFilter = null, string? sizeFilter = null, string? challengeFilter = null,
        string? alignmentFilter = null, string? sort = null, bool includeAlignment = true, bool compact = false)
    {
        var searchBox = Input("Поиск по имени", text: search);
        var types = Select(["Все типы", .. _monsters.Select(monster => monster.Type).Where(value => value.Length > 0).Distinct().Order()], "Тип");
        var sizes = Select(["Все размеры", .. _monsters.Select(monster => monster.Size).Where(value => value.Length > 0).Distinct().Order()], "Размер");
        var challenges = Select(["Любая опасность", .. MonsterRules.ChallengeRatings], "Опасность");
        var alignments = Select(["Любое мировоззрение", .. _monsters.Select(monster => monster.Alignment).Where(value => value.Length > 0).Distinct().Order()], "Мировоззрение");
        var sorting = Select(["По имени", "По опасности"], "Сортировка");

        types.SelectedIndex = 0;
        sizes.SelectedIndex = 0;
        challenges.SelectedIndex = 0;
        alignments.SelectedIndex = 0;
        sorting.SelectedIndex = 0;
        if (typeFilter is not null) types.SelectedItem = typeFilter;
        if (sizeFilter is not null) sizes.SelectedItem = sizeFilter;
        if (challengeFilter is not null) challenges.SelectedItem = challengeFilter;
        if (alignmentFilter is not null) alignments.SelectedItem = alignmentFilter;
        if (sort is not null) sorting.SelectedItem = sort;

        var controls = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(includeAlignment ? "2*,*,*,*,*,*,Auto" : "2*,*,*,*,*,Auto"),
            ColumnSpacing = 8
        };
        var toggle = SortToggle(sortState, onChanged);
        if (compact)
        {
            // Узкая панель: поиск + кнопка порядка, ниже фильтры по два в ряд, чтобы тексты помещались.
            controls.ColumnDefinitions = new ColumnDefinitions("*,*,Auto");
            controls.RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
            controls.RowSpacing = 8;
            Grid.SetColumn(searchBox, 0); Grid.SetColumnSpan(searchBox, 2);
            Grid.SetColumn(toggle, 2);
            Grid.SetRow(types, 1); Grid.SetColumn(types, 0);
            Grid.SetRow(sizes, 1); Grid.SetColumn(sizes, 1); Grid.SetColumnSpan(sizes, 2);
            Grid.SetRow(challenges, 2); Grid.SetColumn(challenges, 0);
            Grid.SetRow(sorting, 2); Grid.SetColumn(sorting, 1); Grid.SetColumnSpan(sorting, 2);
            foreach (var item in new Control[] { searchBox, types, sizes, challenges, sorting, toggle })
                controls.Children.Add(item);
        }
        else
        {
            var items = new List<Control> { searchBox, types, sizes, challenges };
            if (includeAlignment)
                items.Add(alignments);
            items.Add(sorting);
            for (var index = 0; index < items.Count; index++)
            {
                Grid.SetColumn(items[index], index);
                controls.Children.Add(items[index]);
            }
            Grid.SetColumn(toggle, items.Count);
            controls.Children.Add(toggle);
        }

        searchBox.TextChanged += (_, _) => onChanged();
        types.SelectionChanged += (_, _) => onChanged();
        sizes.SelectionChanged += (_, _) => onChanged();
        challenges.SelectionChanged += (_, _) => onChanged();
        alignments.SelectionChanged += (_, _) => onChanged();
        sorting.SelectionChanged += (_, _) => onChanged();

        List<Monster> Get()
        {
            IEnumerable<Monster> monsters = _monsters;
            var query = searchBox.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(query))
                monsters = monsters.Where(monster => monster.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
            if (types.SelectedIndex > 0)
            {
                var value = types.SelectedItem?.ToString();
                monsters = monsters.Where(monster => monster.Type == value);
            }
            if (sizes.SelectedIndex > 0)
            {
                var value = sizes.SelectedItem?.ToString();
                monsters = monsters.Where(monster => monster.Size == value);
            }
            if (challenges.SelectedIndex > 0)
            {
                var value = challenges.SelectedItem?.ToString();
                monsters = monsters.Where(monster => monster.ChallengeRating == value);
            }
            if (includeAlignment && alignments.SelectedIndex > 0)
            {
                var value = alignments.SelectedItem?.ToString();
                monsters = monsters.Where(monster => monster.Alignment == value);
            }

            var comparer = StringComparer.CurrentCultureIgnoreCase;
            int Rank(Monster monster) => Array.IndexOf(MonsterRules.ChallengeRatings, monster.ChallengeRating);
            IOrderedEnumerable<Monster> ordered;
            if (sorting.SelectedItem?.ToString() == "По опасности")
                ordered = sortState.Reverse
                    ? monsters.OrderByDescending(monster => Rank(monster)).ThenByDescending(monster => monster.Name, comparer)
                    : monsters.OrderBy(monster => Rank(monster)).ThenBy(monster => monster.Name, comparer);
            else
                ordered = sortState.Reverse
                    ? monsters.OrderByDescending(monster => monster.Name, comparer)
                    : monsters.OrderBy(monster => monster.Name, comparer);
            return ordered.ToList();
        }

        getMonsters = Get;
        return controls;
    }

    // Поиск и сортировка героев: по имени, уровню, хитам и бонусу к инициативе.
    private Control BuildHeroFilters(SortState sortState, Action onChanged, out Func<List<Hero>> getHeroes, bool compact = false)
    {
        var searchBox = Input("Поиск по имени");
        var sorting = Select(["По имени", "По уровню", "По хитам", "По бонусу к инициативе"], "Сортировка");
        sorting.SelectedIndex = 0;

        var controls = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,*,Auto"), ColumnSpacing = 8 };
        var toggle = SortToggle(sortState, onChanged);
        if (compact)
        {
            // Узкая панель: поиск и кнопка порядка в первой строке, сортировка на всю ширину во второй.
            controls.ColumnDefinitions = new ColumnDefinitions("*,Auto");
            controls.RowDefinitions = new RowDefinitions("Auto,Auto");
            controls.RowSpacing = 8;
            Grid.SetColumn(searchBox, 0);
            Grid.SetColumn(toggle, 1);
            Grid.SetRow(sorting, 1);
            Grid.SetColumnSpan(sorting, 2);
        }
        else
        {
            Grid.SetColumn(searchBox, 0);
            Grid.SetColumn(sorting, 1);
            Grid.SetColumn(toggle, 2);
        }
        controls.Children.Add(searchBox);
        controls.Children.Add(sorting);
        controls.Children.Add(toggle);

        searchBox.TextChanged += (_, _) => onChanged();
        sorting.SelectionChanged += (_, _) => onChanged();

        List<Hero> Get()
        {
            IEnumerable<Hero> heroes = _heroes;
            var query = searchBox.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(query))
                heroes = heroes.Where(hero => hero.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));

            var comparer = StringComparer.CurrentCultureIgnoreCase;
            var mode = Math.Max(0, sorting.SelectedIndex);
            if (mode == 0)
                return (sortState.Reverse
                    ? heroes.OrderByDescending(hero => hero.Name, comparer)
                    : heroes.OrderBy(hero => hero.Name, comparer)).ToList();

            Func<Hero, int> key;
            if (mode == 1) key = hero => hero.Level ?? 0;
            else if (mode == 2) key = hero => hero.HitPoints ?? 0;
            else key = hero => hero.InitiativeBonus;
            return (sortState.Reverse
                ? heroes.OrderByDescending(key).ThenByDescending(hero => hero.Name, comparer)
                : heroes.OrderBy(key).ThenBy(hero => hero.Name, comparer)).ToList();
        }

        getHeroes = Get;
        return controls;
    }

    // Список монстров для добавления в энкаунтер или бой: фильтры, сортировка, выбор изображения.
    private Control BuildMonsterPicker(SortState sortState, Action<Monster, string> onAdd, bool compact = false)
    {
        var root = new StackPanel { Spacing = 10 };
        var list = new StackPanel { Spacing = 6 };
        var imageOverrides = new Dictionary<Guid, string>();
        Func<List<Monster>> getMonsters = () => new List<Monster>();

        string DefaultCover(Monster monster) =>
            monster.ImagePaths.ElementAtOrDefault(monster.SelectedImageIndex ?? 0) ?? monster.ImagePaths.FirstOrDefault() ?? "";

        string CurrentCover(Monster monster) =>
            imageOverrides.TryGetValue(monster.Id, out var overridePath) ? overridePath : DefaultCover(monster);

        void Refresh()
        {
            list.Children.Clear();
            var options = getMonsters();
            if (options.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = _monsters.Count == 0 ? "В коллекции пока нет монстров." : "Монстры не найдены. Измените фильтры.",
                    Foreground = MutedBrushValue
                });
                return;
            }

            foreach (var option in options)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
                var coverBitmap = TryLoadBitmap(CurrentCover(option));
                var thumb = new Border
                {
                    Width = 64,
                    Height = 64,
                    Child = coverBitmap is null ? null : new Image { Source = coverBitmap, Stretch = Stretch.Uniform }
                };
                var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = option.Name, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock
                {
                    Text = $"опасность {option.ChallengeRating} · опыт {FormatXp(MonsterRules.ExperienceFor(option.ChallengeRating))}",
                    FontSize = 12,
                    Foreground = MutedBrushValue
                });
                var pick = ActionButton("🖼 Выбрать изображение", async () =>
                {
                    var chosen = await ChooseMonsterImageAsync(option, CurrentCover(option));
                    if (chosen is null) return;
                    if (chosen.Length == 0) imageOverrides.Remove(option.Id);
                    else imageOverrides[option.Id] = chosen;
                    Refresh();
                });
                var add = ActionButton("Добавить", () => onAdd(option, CurrentCover(option)), primary: true);

                if (compact)
                {
                    // Узкая панель: превью слева, название и под ним кнопки с переносом строки.
                    row.ColumnDefinitions = new ColumnDefinitions("Auto,*");
                    row.RowDefinitions = new RowDefinitions("Auto,Auto");
                    var buttons = new WrapPanel();
                    pick.Margin = new Thickness(0, 0, 8, 6);
                    add.Margin = new Thickness(0, 0, 0, 6);
                    buttons.Children.Add(pick);
                    buttons.Children.Add(add);
                    Grid.SetColumn(thumb, 0); Grid.SetRowSpan(thumb, 2);
                    Grid.SetColumn(text, 1);
                    Grid.SetColumn(buttons, 1); Grid.SetRow(buttons, 1);
                    row.Children.Add(thumb);
                    row.Children.Add(text);
                    row.Children.Add(buttons);
                    list.Children.Add(row);
                    continue;
                }
                Grid.SetColumn(thumb, 0);
                Grid.SetColumn(text, 1);
                Grid.SetColumn(pick, 2);
                Grid.SetColumn(add, 3);
                row.Children.Add(thumb);
                row.Children.Add(text);
                row.Children.Add(pick);
                row.Children.Add(add);
                list.Children.Add(row);
            }
        }

        root.Children.Add(BuildMonsterFilters(sortState, Refresh, out getMonsters, includeAlignment: false, compact: compact));
        root.Children.Add(list);
        Refresh();
        return root;
    }
}
