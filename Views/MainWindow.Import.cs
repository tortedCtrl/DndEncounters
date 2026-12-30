using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace DndEncounters;

public partial class MainWindow
{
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
