using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace DndEncounters;

public partial class MainWindow
{
    private void OnExportClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var page = NewPage();
        page.Children.Add(Heading("Экспорт", "Выберите карточку для сохранения в JSON. Изображения не включаются."));
        void Group<T>(string title, IEnumerable<T> items, Func<T,string> name)
        {
            var list = new StackPanel { Spacing = 6 };
            foreach (var item in items.OrderBy(name))
                list.Children.Add(ActionButton(name(item), async () =>
                {
                    try
                    {
                        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                        {
                            Title = "Экспорт карточки", SuggestedFileName = "DndEncounters.json",
                            DefaultExtension = "json", FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
                        });
                        if (file == null) return;
                        await using (var stream = await file.OpenWriteAsync())
                        {
                            if (stream.CanSeek) stream.SetLength(0);
                            await _store.ExportCard(stream, item);
                        }
                        ShowToast(new TextBlock { Text = "Сохранено · " + file.Name });
                    }
                    catch (Exception ex) { ShowToast(new TextBlock { Text = ex.Message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }); }
                }));
            if (list.Children.Count > 0) page.Children.Add(Collapsible(title, list, false));
        }
        Group("Герои", _library.Heroes, x => x.Name);
        Group("Монстры", _library.Monsters, x => x.Name);
        Group("Энкаунтеры", _library.Encounters, x => x.Name);
        Group("Заклинания", _library.Spells, x => x.Name);
        Group("Снаряжение", _library.Equipment, x => x.Name);
        Group("Магические предметы", _library.MagicItems, x => x.Name);
        Group("Расы", _library.Races, x => x.Name);
        Group("Предыстории", _library.Backgrounds, x => x.Name);
        Group("Классы", _library.Classes, x => x.Name);
        Group("Черты", _library.Feats, x => x.Name);
        if (page.Children.Count == 1) page.Children.Add(Card("Нет сохранённых карточек"));
        SetPage(page);
    }

    private async Task ImportCards()
    {
        ImportButton.IsEnabled = false;
        var errors = new List<string>();
        var count = 0;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Импорт карточек",
                AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"], MimeTypes = ["application/json"] }]
            });
            if (files.Count == 0) return;
            foreach (var file in files)
            {
                try
                {
                    if (!file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Нужен файл JSON.");
                    using var stream = await file.OpenReadAsync();
                    using var buffer = new MemoryStream();
                    await stream.CopyToAsync(buffer);
                    _store.ImportCard(_library, buffer.ToArray());
                    count++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{file.Name} — {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            errors.Add(ex.Message);
        }
        finally
        {
            ImportButton.IsEnabled = true;
        }

        var dialog = new AppDialog
        {
            Title = "Импорт", Width = 540, Height = Math.Min(420, Bounds.Height * .9),
            Background = ThemeBrush("WindowBrush"), Foreground = ThemeBrush("TextBrush"), FontFamily = FontFamily
        };
        var page = new StackPanel { Spacing = 12, Margin = new Thickness(20) };
        page.Children.Add(Card($"Добавлено карточек — {count}", _store.DataDirectory));
        foreach (var error in errors)
            page.Children.Add(new TextBlock { Text = error, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        page.Children.Add(ActionButton("Закрыть", dialog.Close, true));
        dialog.Content = new ScrollViewer { Content = page };
        await dialog.ShowDialog(this);
    }
}
