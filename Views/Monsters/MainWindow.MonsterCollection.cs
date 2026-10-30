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
    private void ShowMonsterCollection(string? search = null, string? typeFilter = null, string? sizeFilter = null,
        string? challengeFilter = null, string? alignmentFilter = null, string? sort = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция монстров", "Сохранённые существа, статблоки и изображения."));

        // Кнопки сверху (дубликаты кнопок внизу страницы).
        var topExportRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        topExportRow.Children.Add(ActionButton("Экспорт статблоков в PDF…", ShowMonsterPdfExport, primary: true));
        topExportRow.Children.Add(ActionButton("Создать монстра", () => ShowMonsterEditor(null)));
        page.Children.Add(topExportRow);

        var listPanel = new StackPanel { Spacing = 8 };
        Func<List<Monster>> getMonsters = () => new List<Monster>();

        void Refresh()
        {
            listPanel.Children.Clear();
            var monsters = getMonsters();
            foreach (var monster in monsters)
                listPanel.Children.Add(BuildMonsterCollectionCard(monster, Refresh));
            if (monsters.Count == 0)
                listPanel.Children.Add(Card("Монстры не найдены", _monsters.Count == 0 ? "Создайте первого монстра." : "Измените фильтры."));
        }

        // Фильтры и сортировка применяются сразу после выбора условия.
        page.Children.Add(BuildMonsterFilters(_monsterSort, Refresh, out getMonsters,
            search, typeFilter, sizeFilter, challengeFilter, alignmentFilter, sort));
        page.Children.Add(listPanel);
        Refresh();

        var exportRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        exportRow.Children.Add(ActionButton("Экспорт статблоков в PDF…", ShowMonsterPdfExport, primary: true));
        exportRow.Children.Add(ActionButton("Создать монстра", () => ShowMonsterEditor(null)));
        page.Children.Add(exportRow);
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }

    private Control BuildMonsterCollectionCard(Monster monster, Action refresh)
    {
        var summary = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var coverPath = monster.ImagePaths.ElementAtOrDefault(monster.SelectedImageIndex ?? 0) ?? monster.ImagePaths.FirstOrDefault() ?? "";
        var coverBitmap = TryLoadBitmap(coverPath);
        if (coverBitmap is not null)
            summary.Children.Add(new Image { Source = coverBitmap, Width = 90, Height = 90, Stretch = Stretch.Uniform });
        summary.Children.Add(new TextBlock
        {
            Text = monster.Name,
            FontWeight = FontWeight.SemiBold,
            FontSize = 20,
            VerticalAlignment = VerticalAlignment.Center
        });
        summary.Children.Add(new TextBlock
        {
            Text = $"Опасность {monster.ChallengeRating} · {FormatXp(MonsterRules.ExperienceFor(monster.ChallengeRating))} опыта",
            Foreground = Brush.Parse(_isLightTheme ? "#676B74" : "#C69A53"),
            VerticalAlignment = VerticalAlignment.Center
        });

        var detailPanel = new StackPanel { Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
        detailPanel.Children.Add(CreateFormattedTextBlock(MonsterDetails(monster)));
        if (monster.ImagePaths.Count > 0)
            detailPanel.Children.Add(BuildImageGrid(monster.ImagePaths));

        // Кнопка удаления стоит справа от кнопки редактирования.
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actionRow.Children.Add(ActionButton("Редактировать", () => ShowMonsterEditor(monster)));
        actionRow.Children.Add(ActionButton("🗑 Удалить монстра", async () =>
        {
            var dialog = new Window
            {
                Title = "Удаление монстра",
                Width = 420,
                Height = 180,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                CanResize = false
            };

            var content = new StackPanel { Margin = new Thickness(20), Spacing = 16 };
            content.Children.Add(new TextBlock
            {
                Text = $"Удалить монстра «{monster.Name}»?",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 16
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 10
            };
            var cancelButton = new Button { Content = "Отмена", MinWidth = 90 };
            var deleteButton = new Button
            {
                Content = "🗑 Удалить",
                Foreground = Brushes.White,
                Background = Brushes.Firebrick
            };
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(deleteButton);
            content.Children.Add(buttons);
            dialog.Content = content;

            cancelButton.Click += (_, _) => dialog.Close(false);
            deleteButton.Click += (_, _) => dialog.Close(true);

            var confirmed = await dialog.ShowDialog<bool>(this);
            if (!confirmed)
                return;

            var index = _monsters.FindIndex(item => item.Id == monster.Id);
            if (index < 0)
                return;

            var removedMonster = _monsters[index];
            _monsters.RemoveAt(index);
            try
            {
                _store.Save("monsters.json", _monsters);
                refresh();
            }
            catch (Exception exception) when (
                exception is IOException
                or UnauthorizedAccessException
                or System.Text.Json.JsonException)
            {
                // Возвращаем монстра в коллекцию, если сохранить изменения не удалось.
                _monsters.Insert(index, removedMonster);
                ShowStatus($"Не удалось удалить монстра: {exception.Message}", isError: true);
            }
        }));
        detailPanel.Children.Add(actionRow);

        var expander = new Expander { Header = summary, Content = detailPanel, Margin = new Thickness(0, 0, 0, 8) };
        expander.Classes.Add("dynamic-card");
        expander.BorderThickness = new Thickness(1);
        expander.Padding = new Thickness(14);
        return expander;
    }
}
