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
    private void ShowMonsterPdfExport()
    {
        var page = NewPage();
        page.Children.Add(Heading("Экспорт статблоков в PDF", "Формат A4 · компактная раскладка · автоматический перенос на следующие страницы."));
        if (_monsters.Count == 0)
        {
            page.Children.Add(Card("Коллекция пуста", "Сначала создайте или сохраните монстров."));
            SetPage(page);
            return;
        }

        var includeImages = new CheckBox
        {
            Content = "Добавлять фото в статблок",
            IsChecked = true,
            IsThreeState = false
        };
        page.Children.Add(includeImages);
        var includeDescription = new CheckBox
        {
            Content = "Добавлять описание в статблок",
            IsChecked = true,
            IsThreeState = false
        };
        page.Children.Add(includeDescription);
        var checkboxes = new Dictionary<Guid, CheckBox>();
        var list = new StackPanel { Spacing = 5 };
        foreach (var monster in _monsters.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var check = new CheckBox
            {
                Content = $"{monster.Name} · опасность {monster.ChallengeRating}",
                IsChecked = false,
                Margin = new Thickness(2, 4)
            };
            checkboxes[monster.Id] = check;
            list.Children.Add(check);
        }
        page.Children.Add(list);
        var selectionButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        selectionButtons.Children.Add(ActionButton("Выбрать всех", () =>
        {
            foreach (var check in checkboxes.Values) check.IsChecked = true;
        }));
        selectionButtons.Children.Add(ActionButton("Снять выбор", () =>
        {
            foreach (var check in checkboxes.Values) check.IsChecked = false;
        }));
        page.Children.Add(selectionButtons);
        page.Children.Add(ActionButton("Экспортировать выбранных в PDF…", async () =>
        {
            var chosen = _monsters.Where(m => checkboxes.TryGetValue(m.Id, out var check) && check.IsChecked == true).ToList();
            if (chosen.Count == 0) { ShowStatus("Выберите хотя бы одного монстра.", isError: true); return; }
            try
            {
                var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Экспорт статблоков в PDF",
                    SuggestedFileName = chosen.Count == 1 ? $"{SafePdfName(chosen[0].Name)}.pdf" : "Статблоки монстров.pdf",
                    DefaultExtension = "pdf",
                    FileTypeChoices = [new FilePickerFileType("PDF") { Patterns = ["*.pdf"] }]
                });
                var path = file?.TryGetLocalPath();
                if (path is null) return;
                MonsterPdfExporter.Export(chosen, path, includeImages.IsChecked == true, includeDescription.IsChecked == true,
                    _store.ResolveImagePath);
                ShowStatus($"Экспортировано монстров: {chosen.Count}. PDF сохранён: {path}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                ShowStatus($"Не удалось создать PDF: {ex.Message}", isError: true);
            }
        }, primary: true));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }
}
