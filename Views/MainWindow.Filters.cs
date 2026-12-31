using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed class SortState { public int Index; public bool Reverse; }

    private readonly SortState _monsterSort = new();
    private readonly SortState _heroSort = new();
    private readonly SortState _spellSort = new();
    private readonly SortState _encounterSort = new();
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

    // Список монстров для добавления в энкаунтер или бой: фильтры, сортировка, выбор изображения.
    private Control BuildMonsterPicker(SortState sortState, Action<Monster, string> onAdd, bool compact = false)
    {
        var root = new StackPanel { Spacing = 10 };
        var list = new StackPanel { Spacing = 6 };
        var imageOverrides = new Dictionary<Guid, string>();
        var filters = new CollectionFilters<Monster>(this, MonsterFields(_monsters.Concat(Bestiary2014.Cards).ToList()), sortState);

        string DefaultCover(Monster monster) =>
            monster.ImagePaths.ElementAtOrDefault(monster.SelectedImageIndex ?? 0) ?? monster.ImagePaths.FirstOrDefault() ?? "";

        string CurrentCover(Monster monster) =>
            imageOverrides.TryGetValue(monster.Id, out var overridePath) ? overridePath : DefaultCover(monster);

        void Refresh()
        {
            list.Children.Clear();
            var options = filters.Results();
            if (options.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "Монстры не найдены. Измените фильтры.",
                    Foreground = MutedBrushValue
                });
                return;
            }

            void Append(int start)
            {
                foreach (var option in options.Skip(start).Take(20))
                {
                    var row = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
                    var coverBitmap = TryLoadBitmap(CurrentCover(option), 128);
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
                if (start + 20 < options.Count)
                    list.Children.Add(ActionButton("Показать ещё", () =>
                    {
                        list.Children.RemoveAt(list.Children.Count - 1);
                        Append(start + 20);
                    }));
            }
            Append(0);
        }

        root.Children.Add(filters.BuildPicker(Refresh, compact));
        root.Children.Add(list);
        Refresh();
        return root;
    }
}
