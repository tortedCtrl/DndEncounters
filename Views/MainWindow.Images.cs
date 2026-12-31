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

public partial class MainWindow
{
    private Bitmap? TryLoadBitmap(string? path, int thumbnailWidth = 0)
    {
        var fullPath = _store.ResolveImagePath(path);
        if (!File.Exists(fullPath)) return null;
        try
        {
            if (thumbnailWidth <= 0) return new Bitmap(fullPath);
            using var stream = File.OpenRead(fullPath);
            return Bitmap.DecodeToWidth(stream,thumbnailWidth);
        }
        catch (Exception) { return null; }
    }

    // Изображения монстра сеткой: 4 в ряд.
    private Control BuildImageGrid(IEnumerable<string> paths, double height = 130)
    {
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (var path in paths)
        {
            var bitmap = TryLoadBitmap(path);
            Control cell = bitmap is null
                ? new TextBlock { Text = "Изображение утеряно", FontStyle = FontStyle.Italic, Foreground = Brush.Parse("#D97777"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) }
                : new Image { Source = bitmap, Height = height, Stretch = Stretch.Uniform, Margin = new Thickness(4) };
            grid.Children.Add(cell);
        }
        return grid;
    }

    private async Task<string?> PickImageFileAsync(string title, TopLevel? owner = null)
    {
        var files = await (owner?.StorageProvider ?? StorageProvider).OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Изображения") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"] }]
        });
        if (files.FirstOrDefault() is not { } file) return null;
        try { return await GetImagePathAsync(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            ShowStatus($"Не удалось открыть изображение. {ex.Message}", isError: true);
            return null;
        }
    }

    private async Task<string?> GetImagePathAsync(IStorageFile file)
    {
        if (file.TryGetLocalPath() is { } path && File.Exists(path)) return path;
        // На телефоне поставщик может вернуть URI, доступный только через поток.
        var extension = Path.GetExtension(file.Name).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp"))
            throw new NotSupportedException("Формат изображения не поддерживается.");
        var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        try
        {
            await using var input = await file.OpenReadAsync();
            await using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                await input.CopyToAsync(output);
            return _store.ImportImage(temp);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private async Task<string?> PickImageAsync(string title, TopLevel? owner = null)
    {
        var local = await PickImageFileAsync(title, owner);
        return local is null ? null : ImportPickedImage(local);
    }

    private string? ImportPickedImage(string local)
    {
        try { return _store.ImportImage(local); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            ShowStatus($"Не удалось скопировать изображение в библиотеку. {ex.Message}", isError: true);
            return null;
        }
    }

    // Выбор изображения монстра для боя с предпросмотром. Файл монстра не меняется.
    // Результат: null - отмена, "" - вернуть основное, иначе путь к изображению.
    private async Task<string?> ChooseMonsterImageAsync(Monster monster, string currentPath)
    {
        var dialog = new AppDialog()
        {
            Title = $"Изображение: {monster.Name}",
            Width = 760,
            Height = 700,

            Background = Background
        };
        var selected = currentPath;
        var preview = new Image { Height = 300, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        var status = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var thumbs = new List<(string Path, Border Frame)>();
        var thumbPanel = new WrapPanel();

        void UpdateSelection()
        {
            preview.Source = TryLoadBitmap(selected);
            status.Text = string.IsNullOrWhiteSpace(selected) ? "Изображение не выбрано" : Path.GetFileName(selected);
            foreach (var (thumbPath, frame) in thumbs)
                frame.BorderBrush = thumbPath == selected ? Brush.Parse("#C69A53") : Brushes.Transparent;
        }

        foreach (var path in monster.ImagePaths)
        {
            var thumbPath = path;
            var bitmap = TryLoadBitmap(path);
            if (bitmap is null) continue;
            var frame = new Border
            {
                BorderThickness = new Thickness(3),
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(4),
                Cursor = new Cursor(StandardCursorType.Hand),
                Background = Brushes.Transparent,
                Child = new Image { Source = bitmap, Width = 120, Height = 100, Stretch = Stretch.Uniform }
            };
            frame.PointerPressed += (_, _) => { selected = thumbPath; UpdateSelection(); };
            thumbs.Add((path, frame));
            thumbPanel.Children.Add(frame);
        }

        var pickFile = new Button { Content = "Выбрать файл…", Classes = { "quiet" } };
        pickFile.Click += async (_, _) =>
        {
            var picked = await PickImageAsync("Выберите изображение", TopLevel.GetTopLevel(dialog));
            if (picked is null) return;
            selected = picked;
            UpdateSelection();
        };
        var reset = new Button { Content = "Вернуть основное", Classes = { "quiet" } };
        reset.Click += (_, _) => dialog.Close("");
        var apply = new Button { Content = "Применить", Classes = { "primary" } };
        apply.Click += (_, _) => dialog.Close(string.IsNullOrWhiteSpace(selected) ? "" : selected);
        var cancel = new Button { Content = "Отмена", Classes = { "quiet" } };
        cancel.Click += (_, _) => dialog.Close(null);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(pickFile);
        buttons.Children.Add(reset);
        buttons.Children.Add(cancel);
        buttons.Children.Add(apply);

        var content = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        content.Children.Add(new TextBlock { Text = "Предпросмотр", FontWeight = FontWeight.SemiBold });
        content.Children.Add(preview);
        content.Children.Add(status);
        content.Children.Add(new TextBlock { Text = "Изображения монстра", FontWeight = FontWeight.SemiBold });
        content.Children.Add(thumbPanel);
        content.Children.Add(buttons);
        var dialogScroll = new ScrollViewer { Content = content };
        DisableAutoScrollToFocus(dialogScroll, content);
        dialog.Content = dialogScroll;
        UpdateSelection();
        return await dialog.ShowDialog<string?>(this);
    }
}
