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
    private async void ShowHeroEditor(Hero? existing)
    {
        var hero = existing ?? new Hero();
        var page = NewPage();
        page.Children.Add(Heading(existing is null ? "Создать героя" : "Редактировать героя", "Можно добавить одно изображение."));
        var name = Input("Имя героя", hero.Name);
        var hp = Input("Хиты", hero.HitPoints?.ToString() ?? "");
        var level = Input("Уровень", hero.Level?.ToString() ?? "");
        var initiative = Input("Бонус инициативы", hero.InitiativeBonus.ToString());
        var preview = new Image { Width = 180, Height = 150, Stretch = Stretch.Uniform };
        void RefreshPreview() { try { preview.Source = !string.IsNullOrWhiteSpace(hero.ImagePath) && File.Exists(hero.ImagePath) ? new Bitmap(hero.ImagePath) : null; } catch { preview.Source = null; } }
        RefreshPreview();
        var status = new TextBlock { Text = string.IsNullOrWhiteSpace(hero.ImagePath) ? "Изображение не выбрано" : Path.GetFileName(hero.ImagePath) };
        page.Children.Add(Field("Имя", name)); page.Children.Add(Field("Хиты", hp)); page.Children.Add(Field("Уровень", level)); page.Children.Add(Field("Бонус инициативы", initiative));
        page.Children.Add(preview); page.Children.Add(status);
        var heroImageButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        heroImageButtons.Children.Add(ActionButton("Выбрать изображение…", async () =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Выберите изображение героя", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("Изображения") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"] }] });
            var local = files.FirstOrDefault()?.TryGetLocalPath(); if (local is null) return;
            hero.ImagePath = _store.ImportImage(local); status.Text = Path.GetFileName(hero.ImagePath); RefreshPreview();
        }));
        // Кнопка удаления изображения стоит справа от кнопки выбора.
        heroImageButtons.Children.Add(ActionButton("Удалить изображение", () => { hero.ImagePath = ""; preview.Source = null; status.Text = "Изображение не выбрано"; }));
        page.Children.Add(heroImageButtons);

        var heroSaveButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        heroSaveButtons.Children.Add(ActionButton("Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { ShowStatus("Введите имя героя.", isError: true); return; }
            hero.Name = name.Text.Trim(); hero.HitPoints = ParseInt(hp.Text); hero.Level = ParseInt(level.Text); hero.InitiativeBonus = ParseInt(initiative.Text) ?? 0;
            if (existing is null) _heroes.Add(hero);
            _store.Save("heroes.json", _heroes); ShowHeroCollection();
        }, primary: true));
        // Кнопка отмены стоит справа от кнопки сохранения.
        heroSaveButtons.Children.Add(ActionButton("Отмена", ShowHeroCollection));
        page.Children.Add(heroSaveButtons);
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }
}
