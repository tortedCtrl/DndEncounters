using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    // Состояние фильтров на время игры с открытым листом. Не меняет другие коллекции.
    private sealed class CollectionSelection
    {
        public SortState Sort { get; } = new();
        public string Search = "";
        public Dictionary<string, HashSet<string>> Values { get; } = [];
    }

    private void AddCollection<T>(StackPanel page, CollectionFields<T> fields, SortState sort,
        Func<T, Action, Control> card, Func<Control> empty, Control? action = null, int spacing = 8,
        double? maxListHeight = null, CollectionSelection? selection = null, Control? filterHint = null,
        Func<T,int?>? groupLevel = null, Func<int,Control>? groupHeading = null, int? batchSize = null)
    {
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var panel = new CollectionFilters<T>(this, fields, sort, selection);
        var list = new StackPanel { Spacing = spacing };

        void Refresh()
        {
            list.Children.Clear();
            int? previous = null;
            var results = panel.Results();
            int position = 0;
            void Append()
            {
                int end = Math.Min(results.Count,position + (batchSize ?? results.Count));
                while (position < end)
                {
                    var item = results[position++];
                    if (groupLevel?.Invoke(item) is int level && level != previous && groupHeading != null)
                    {
                        list.Children.Add(groupHeading(level));
                        previous = level;
                    }
                    list.Children.Add(card(item, Refresh));
                }
                if (position < results.Count)
                    list.Children.Add(ActionButton($"Показать ещё · {position} из {results.Count}", () =>
                    {
                        list.Children.RemoveAt(list.Children.Count - 1);
                        Append();
                    }));
            }
            Append();
            if (list.Children.Count == 0) list.Children.Add(empty());
        }

        page.Children.Add(panel.Build(Refresh, action, filterHint));
        page.Children.Add(maxListHeight is double height ? new ScrollViewer { Content = list, MaxHeight = height } : list);
        Refresh();
    }

    private sealed class CollectionFilters<T>(MainWindow owner, CollectionFields<T> fields, SortState sort, CollectionSelection? selection = null)
    {
        private readonly TextBox search = owner.Input(fields.SearchHint);
        private readonly ComboBox sorting = owner.Select(fields.SortLabels, "Сортировка");
        private readonly StackPanel options = new() { IsVisible = false };
        private readonly TextBlock summary = new() { IsVisible = false, TextWrapping = TextWrapping.Wrap, Foreground = owner.MutedBrushValue };
        private readonly List<CheckBox> checks = [];
        private bool resetting;

        public List<T> Results() => fields.Apply(search.Text, sort.Index, sort.Reverse);

        private Button Bind(Action refresh)
        {
            sorting.SelectedIndex = sort.Index;
            sorting.SelectionChanged += (_, _) =>
            {
                if (sorting.SelectedIndex < 0) return;
                sort.Index = sorting.SelectedIndex;
                refresh();
            };
            if (selection != null) search.Text = selection.Search;
            search.TextChanging += (_, _) =>
            {
                if (selection != null) selection.Search = search.Text ?? "";
                if (!resetting) refresh();
            };
            return owner.SortToggle(sort, refresh);
        }

        private ComboBox Single(CollectionFields<T>.Filter field, string label, Action changed)
        {
            var combo = owner.Select([label, .. field.Options], field.Title);
            combo.SelectedIndex = field.Selected.Count == 0 ? 0 : field.Options.ToList().IndexOf(field.Selected.First()) + 1;
            combo.SelectionChanged += (_, _) =>
            {
                field.Selected.Clear();
                if (combo.SelectedIndex > 0 && combo.SelectedItem is string value) field.Selected.Add(value);
                changed();
            };
            return combo;
        }

        private Button Multi(CollectionFields<T>.Filter field, Action changed)
        {
            var title = field.Title;
            var active = field.Selected;
            var panel = new WrapPanel { ItemSpacing = 16, LineSpacing = 4 };
            var scroll = new ScrollViewer { MaxHeight = 210, Content = panel };
            var button = owner.ActionButton(title, () =>
            {
                var close = options.IsVisible && options.Children.Contains(scroll);
                options.Children.Clear();
                if (!close) options.Children.Add(scroll);
                options.IsVisible = !close;
            });
            button.Content = active.Count == 0 ? title + " ▾" : $"{title} ({active.Count}) ▾";
            foreach (var value in field.Options)
            {
                var check = new CheckBox { Content = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap } };
                check.IsChecked = active.Contains(value);
                check.IsCheckedChanged += (_, _) =>
                {
                    if (check.IsChecked == true) active.Add(value);
                    else active.Remove(value);
                    button.Content = active.Count == 0 ? title + " ▾" : $"{title} ({active.Count}) ▾";
                    changed();
                };
                panel.Children.Add(check);
                checks.Add(check);
            }
            button.IsEnabled = panel.Children.Count > 0;
            return button;
        }

        public Control Build(Action refresh, Control? action, Control? filterHint = null)
        {
            var toggle = Bind(refresh);
            sorting.MinWidth = 160;
            var filters = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
            var flags = new List<ComboBox>();

            void UpdateSummary()
            {
                summary.Text = string.Join(" · ", fields.Filters.Where(f => f.Selected.Count > 0)
                    .Select(f => f.IsFlag ? f.Selected.Single() : $"{f.Title}: {string.Join(", ", f.Selected)}"));
                summary.IsVisible = summary.Text.Length > 0;
            }
            void Changed()
            {
                if (resetting) return;
                UpdateSummary();
                refresh();
            }

            foreach (var field in fields.Filters)
            {
                if (selection != null)
                {
                    if (selection.Values.TryGetValue(field.Title, out var saved))
                        field.Selected.UnionWith(field.Options.Where(saved.Contains));
                    selection.Values[field.Title] = field.Selected;
                }
                if (field.IsFlag)
                {
                    var combo = Single(field, field.Title, Changed);
                    flags.Add(combo);
                    filters.Children.Add(combo);
                }
                else filters.Children.Add(Multi(field, Changed));
            }
            UpdateSummary();
            var reset = owner.ActionButton("Сбросить фильтры", () =>
            {
                resetting = true;
                foreach (var check in checks) check.IsChecked = false;
                foreach (var flag in flags) flag.SelectedIndex = 0;
                search.Text = "";
                options.IsVisible = false;
                resetting = false;
                Changed();
            });

            if (fields.Filters.Count == 0 && action == null)
                return FieldRow("*,Auto,Auto,Auto", search, sorting, toggle, reset);
            filters.Children.Add(reset);
            if (filterHint != null) filters.Children.Add(filterHint);
            var row = action == null
                ? FieldRow("*,Auto,Auto", search, sorting, toggle)
                : FieldRow("*,Auto,Auto,Auto", search, sorting, toggle, action);
            return new StackPanel { Spacing = 8, Children = { row, filters, options, summary } };
        }

        // Для добавления в сцену и бой показываем только поля с одиночным выбором.
        public Control BuildPicker(Action refresh, bool compact)
        {
            var toggle = Bind(refresh);
            var choices = new List<Control>();
            foreach (var field in fields.Filters)
            {
                if (field.PickerLabel is not string label) continue;
                var combo = Single(field, label, refresh);
                combo.SelectionBoxItemTemplate = new FuncDataTemplate<string>((text, _) =>
                    new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
                choices.Add(combo);
            }

            if (!compact)
            {
                search.Width = 200;
                var row = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { search } };
                foreach (var combo in choices) row.Children.Add(combo);
                row.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, Children = { sorting, toggle }
                });
                return row;
            }

            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { search, toggle } };
            Grid.SetColumn(toggle, 1);
            var panel = new StackPanel { Spacing = 8, Children = { top } };
            choices.Add(sorting);
            for (var i = 0; i < choices.Count; i += 2)
            {
                if (i + 1 == choices.Count) panel.Children.Add(choices[i]);
                else
                {
                    Grid.SetColumn(choices[i + 1], 1);
                    panel.Children.Add(new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8,
                        Children = { choices[i], choices[i + 1] }
                    });
                }
            }
            return panel;
        }
    }
}
