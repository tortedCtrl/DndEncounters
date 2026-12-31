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
    internal static CollectionFields<Hero> HeroFields(IEnumerable<Hero> heroes)
    {
        var fields = new CollectionFields<Hero>(heroes, h => h.Name);
        fields.Number("Уровень", h => h.Level, "По уровню");
        fields.Number("Максимум хитов", h => h.MaxHitPoints, "По максимуму хитов");
        fields.Number("Бонус инициативы", h => h.InitiativeBonus, "По бонусу к инициативе", FormatModifier);
        fields.Text("Класс", h => h.Sheet == null ? "" : string.Join(", ", h.Sheet.Classes.Select(c => c.Name)), search: true, separator: ',');
        fields.Text("Раса", h => h.Sheet?.Race?.Name ?? h.Sheet?.Get("Раса") ?? "", search: true);
        return fields;
    }

    // В сцене и бою поля из коллекции показываем только для чтения.
    // Если максимум не задан, его можно указать для конкретного боя.
    private static void FillParticipantFields(Hero? hero, TextBox name, TextBox hp, TextBox level,
        TextBox initiative, bool inCombat)
    {
        name.Text = hero?.Name ?? "";
        hp.Text = hero?.MaxHitPoints?.ToString() ?? "";
        level.Text = hero?.Level?.ToString() ?? "";
        initiative.Text = hero?.InitiativeBonus.ToString() ?? "";
        name.IsReadOnly = level.IsReadOnly = initiative.IsReadOnly = hero is not null;
        hp.IsReadOnly = hero is not null && (!inCombat || hero.MaxHitPoints.HasValue);
    }

    private void ShowQuickHeroEditor(Hero? existing, bool fromDraft = false)
    {
        var hero = existing?.CopyForEditing() ?? new Hero();
        var page = NewPage();
        page.Children.Add(Heading(existing is null ? "Создать героя" : "Редактировать героя", "Можно добавить одно изображение."));
        var name = Input("Имя героя", hero.Name);
        var hp = Input("Максимум хитов", hero.MaxHitPoints?.ToString() ?? "");
        var level = Input("Уровень", hero.Level?.ToString() ?? "");
        var initiative = Input("Бонус инициативы", hero.InitiativeBonus.ToString());
        var preview = new Image { Width = 180, Height = 150, Stretch = Stretch.Uniform };
        var status = new TextBlock();
        void SetPortrait(string path)
        {
            hero.ImagePath = path;
            preview.Source = TryLoadBitmap(path);
            status.Text = string.IsNullOrWhiteSpace(path) ? "Изображение не выбрано" : Path.GetFileName(path);
        }
        SetPortrait(hero.ImagePath);
        page.Children.Add(Field("Имя", name)); page.Children.Add(Field("Максимум хитов", hp)); page.Children.Add(Field("Уровень", level)); page.Children.Add(Field("Бонус инициативы", initiative));
        page.Children.Add(preview); page.Children.Add(status);
        var heroImageButtons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        heroImageButtons.Children.Add(ActionButton("Выбрать изображение…", async () =>
        {
            var picked = await PickImageFileAsync("Выберите изображение героя");
            if (picked is not null) SetPortrait(picked);
        }));
        // Кнопка удаления изображения стоит справа от кнопки выбора.
        heroImageButtons.Children.Add(ActionButton("Удалить изображение", () => SetPortrait("")));
        page.Children.Add(heroImageButtons);

        var heroSaveButtons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        heroSaveButtons.Children.Add(ActionButton("Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { ShowStatus("Введите имя героя.", isError: true); return; }
            var updated = _heroes.ToList();
            if (existing is null || fromDraft) updated.Add(hero);
            else
            {
                var index = updated.IndexOf(existing);
                if (index < 0) { ShowStatus("Карточка больше не доступна. Откройте коллекцию заново.", isError: true); return; }
                updated[index] = hero;
            }
            if (hero.ImagePath != existing?.ImagePath && Path.IsPathFullyQualified(hero.ImagePath))
            {
                var imported = ImportPickedImage(hero.ImagePath);
                if (imported is null) return;
                hero.ImagePath = imported;
            }
            hero.Name = name.Text.Trim();
            hero.MaxHitPoints = ParseInt(hp.Text);
            hero.Level = ParseInt(level.Text);
            hero.InitiativeBonus = ParseInt(initiative.Text) ?? 0;
            if (!TrySaveHeroes(updated, hero.Id)) return;
            _heroes.Clear();
            _heroes.AddRange(updated);
            ShowHeroCollection();
        }, primary: true));
        // Кнопка отмены стоит справа от кнопки сохранения.
        heroSaveButtons.Children.Add(ActionButton("Продолжить позже", () =>
        {
            hero.Name = name.Text?.Trim() ?? "";
            hero.MaxHitPoints = ParseInt(hp.Text);
            hero.Level = ParseInt(level.Text);
            hero.InitiativeBonus = ParseInt(initiative.Text) ?? 0;
            KeepDraft(hero);
        }));
        heroSaveButtons.Children.Add(ActionButton("Отмена", ShowHeroCollection));
        page.Children.Add(heroSaveButtons);
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }

    private bool TrySaveHeroes(List<Hero> heroes, Guid changedId)
    {
        try
        {
            _store.Save("heroes.json", heroes, changedId);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowStatus($"Не удалось сохранить героев. {ex.Message}", isError: true);
            return false;
        }
    }
}
