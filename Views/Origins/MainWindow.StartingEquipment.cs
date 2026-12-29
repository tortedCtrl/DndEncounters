using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Func<List<StartingItem>> AddStartingEquipment(StackPanel parent, List<StartingItem> original)
    {
        var enabled = new CheckBox { Content = "Добавить снаряжение из библиотеки или коллекции", IsChecked = original.Count > 0 };
        var warning = EditorNote();
        warning.Text = "При сохранении выбранные предметы будут убраны из предыстории. Верните галочку, чтобы их оставить.";
        var panel = new StackPanel { Spacing = 10 };
        var rows = new StackPanel { Spacing = 6 };
        var picker = new StackPanel { Spacing = 8 };
        var sort = new SortState();
        var selected = original.ToDictionary(i => i.Id, i => i.Name);
        var quantities = original.ToDictionary(i => i.Id, i => i.Quantity.ToString());
        parent.Children.Add(enabled);
        parent.Children.Add(warning);
        parent.Children.Add(panel);
        panel.Children.Add(ActionButton("Создать снаряжение", CreateEquipment, primary: true));
        panel.Children.Add(rows);
        panel.Children.Add(picker);

        void Refresh()
        {
            rows.Children.Clear();
            foreach (var (id, name) in selected)
            {
                quantities.TryAdd(id, "1");
                var amount = Input("От 1", text: quantities[id]);
                amount.TextChanging += (_, _) => quantities[id] = amount.Text ?? "";
                rows.Children.Add(FieldRow("*,130", new TextBlock
                {
                    Text = name, TextWrapping = TextWrapping.Wrap, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                }, Field("Количество", amount, true)));
            }
        }

        CheckBox Option(Guid id, string name, string label)
        {
            var text = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
            if (selected.TryGetValue(id, out var saved) && saved != name)
                text.Text += $" · Сохранено «{saved}». Выберите заново для обновления.";
            var check = new CheckBox { Content = text, IsChecked = selected.ContainsKey(id) };
            check.IsCheckedChanged += (_, _) =>
            {
                text.Text = label;
                if (check.IsChecked == true) selected[id] = name;
                else selected.Remove(id);
                Refresh();
            };
            return check;
        }

        void CreateEquipment()
        {
            var background = _pageScroll!;
            var offset = background.Offset;
            var status = _status;
            ShowItemEditor<HomebrewEquipment>(null, _library.SaveEquipment, id =>
            {
                _pageScroll = background;
                _status = status;
                ContentHost.Content = background;
                if (id.HasValue)
                {
                    var item = _library.Equipment.Single(i => i.Id == id.Value);
                    selected[item.Id] = item.Name;
                    Refresh();
                    BuildPicker();
                    ShowToast(new TextBlock
                    {
                        Text = $"«{item.Name}» сохранено в коллекции и добавлено в предысторию.",
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                Dispatcher.UIThread.Post(() =>
                {
                    if (_pageScroll != background) return;
                    background.Offset = offset;
                    if (id.HasValue && rows.Children.Count > 0) rows.Children[^1].BringIntoView();
                }, DispatcherPriority.Loaded);
            });
        }

        void BuildPicker()
        {
            picker.Children.Clear();
            var items = _library.Equipment.Concat(Equipment2014.Items).ToList();
            var ids = items.Select(i => i.Id).ToHashSet();
            foreach (var entry in original.Where(i => !ids.Contains(i.Id)))
                picker.Children.Add(Option(entry.Id, entry.Name, $"{entry.Name} · Нет в коллекции"));
            if (items.Count == 0)
            {
                picker.Children.Add(Card("Коллекция снаряжения пуста", "Нажмите «Создать снаряжение», чтобы добавить первый предмет."));
                return;
            }
            AddCollection(picker, EquipmentFields(items), sort,
                (item, _) => Option(item.Id, item.Name, $"{item.Name} · {item.Category}"),
                () => Card("Предметы не найдены", "Измените запрос или сбросьте фильтры."), spacing: 2, maxListHeight: 260);
        }

        void Toggle()
        {
            panel.IsVisible = enabled.IsChecked == true;
            warning.IsVisible = !panel.IsVisible && original.Count > 0;
            if (!panel.IsVisible || picker.Children.Count > 0) return;
            Refresh();
            BuildPicker();
        }

        enabled.IsCheckedChanged += (_, _) => Toggle();
        Toggle();
        return () => enabled.IsChecked == true
            ? selected.Select(i => new StartingItem(i.Key, i.Value, ParseInt(quantities[i.Key]) ?? 0)).ToList()
            : [];
    }
}
