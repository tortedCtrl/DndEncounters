using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Control DisplayTable(List<string[]> rows, string? widths = null, Func<int, int, Control?>? renderCell = null)
    {
        var count = rows[0].Length;
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(widths ?? (count == 2 ? "*,3*" : string.Join(",", rows[0].Select(_ => "*")))),
            MinWidth = widths == null ? count * 100 : 680
        };
        for (var r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var col = 0; col < count; col++)
            {
                var value = rows[r][col];
                var text = widths == null ? FormattedLines(value) : new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
                if (r == 0) text.FontWeight = FontWeight.SemiBold;
                var cell = new Border
                {
                    BorderThickness = new Thickness(col == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1),
                    BorderBrush = ThemeBrush("BorderBrush"), Background = ThemeBrush(r == 0 ? "RaisedBrush" : r % 2 == 0 ? "InputBrush" : "CardBrush"),
                    Padding = new Thickness(6, 5), Child = renderCell?.Invoke(r, col) ?? text
                };
                Grid.SetColumn(cell, col);
                Grid.SetRow(cell, r);
                grid.Children.Add(cell);
            }
        }
        var scroll = TableScroll();
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        grid.Width = grid.MinWidth;
        scroll.Content = grid;
        return scroll;
    }

    // При горизонтальной прокрутке Grid получает неограниченную ширину, и переносы строк пропадают.
    private static ScrollViewer TableScroll()
    {
        var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.SizeChanged += (_, args) =>
        {
            if (scroll.Content is Grid grid) grid.Width = Math.Max(grid.MinWidth, args.NewSize.Width);
        };
        return scroll;
    }

    private async void EditTable(TextBox input)
    {
        var text = input.Text ?? "";
        var caret = input.CaretIndex;
        var original = TextTable.Find(text).FirstOrDefault(t => caret >= t.Start && caret <= t.End);
        var dialog = new Window
        {
            Title = original == null ? "Вставить таблицу" : "Изменить таблицу",
            Width = 780, Height = 560, MinWidth = 480, MinHeight = 320, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = ThemeBrush("CardBrush"), Foreground = ThemeBrush("TextBrush"), FontFamily = FontFamily
        };
        var actions = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var templates = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, IsVisible = original == null };
        var status = EditorNote();
        var scroll = TableScroll();
        var cells = new List<List<TextBox>>();
        var rows = 0;
        var columns = 0;
        void Draw(int height, int width)
        {
            if (height < 2 || width is < 2 or > 12) return;
            rows = height;
            columns = width;
            var grid = new Grid { RowSpacing = 4, ColumnSpacing = 4,
                ColumnDefinitions = new ColumnDefinitions(width == 2 ? "*,3*" : string.Join(",", Enumerable.Repeat("*", width))),
                MinWidth = width * 152 };
            grid.Width = Math.Max(grid.MinWidth, scroll.Bounds.Width);
            scroll.Content = grid;
            for (var r = 0; r < height; r++)
            {
                if (cells.Count <= r) cells.Add([]);
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                for (var c = 0; c < width; c++)
                {
                    if (cells[r].Count <= c)
                    {
                        var box = Input(r == 0 ? $"Заголовок {c + 1}" : "");
                        box.TextWrapping = TextWrapping.Wrap;
                        if (r == 0) box.FontWeight = FontWeight.Bold;
                        box.TextChanging += (_, _) => templates.IsVisible = false;
                        cells[r].Add(box);
                    }
                    var inputCell = cells[r][c];
                    (inputCell.Parent as Grid)?.Children.Remove(inputCell);
                    Grid.SetRow(inputCell, r);
                    Grid.SetColumn(inputCell, c);
                    grid.Children.Add(inputCell);
                }
            }
            status.Text = $"Строк — {rows - 1} · Столбцов — {columns} из 12. Первая строка — заголовки. Для повторной правки поставьте курсор в таблицу.";
        }
        void Populate(List<string[]> values)
        {
            Draw(values.Count, values[0].Length);
            for (var r = 0; r < rows; r++)
                for (var c = 0; c < columns; c++) cells[r][c].Text = values[r][c];
            templates.IsVisible = false;
        }
        if (original == null) Draw(4, 2);
        else Populate(original.Rows);
        templates.Children.Add(ActionButton("d100 · 01–02 … 99–100", () => Populate(TextTable.Percentile(2))));
        templates.Children.Add(ActionButton("d100 · 100 значений", () => Populate(TextTable.Percentile(1))));
        actions.Children.Add(ActionButton("+ Строка", () => Draw(rows + 1, columns)));
        actions.Children.Add(ActionButton("− Строка", () => Draw(rows - 1, columns)));
        actions.Children.Add(ActionButton("+ Столбец", () => Draw(rows, columns + 1)));
        actions.Children.Add(ActionButton("− Столбец", () => Draw(rows, columns - 1)));
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(ActionButton("Отмена", () => dialog.Close()));
        footer.Children.Add(ActionButton(original == null ? "Вставить" : "Применить", () =>
        {
            var values = cells.Take(rows).Select(row => row.Take(columns).Select(OriginText).ToArray()).ToList();
            var result = TextTable.Insert(text, caret, original, values);
            input.Text = result.Text;
            input.CaretIndex = result.Caret;
            dialog.Close();
        }, true));
        Grid.SetRow(scroll, 1);
        Grid.SetRow(footer, 2);
        dialog.Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 12, Margin = new Thickness(18),
            Children = { new StackPanel { Spacing = 8, Children = { status, templates, actions } }, scroll, footer }
        };
        await dialog.ShowDialog(this);
        input.Focus();
    }
}
