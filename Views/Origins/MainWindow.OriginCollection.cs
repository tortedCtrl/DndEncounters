using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private readonly SortState _backgroundSort = new();
    private readonly SortState _featSort = new();
    private readonly SortState _raceSort = new();

    private void ShowRaceCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция рас", "Homebrew · Раскройте карточку, чтобы посмотреть особенности и варианты расы."));
        AddCollection(page, RaceFields(_library.Races), _raceSort,
            (race, refresh) => OriginCard(race, race.Id == selected, "расу", () => ShowRaceEditor(race),
                () => _library.DeleteRace(race), refresh),
            () => _library.Races.Count == 0 ? Card("Коллекция пока пуста", "Создайте первую расу.")
                : Card("Расы не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать расу", () => ShowRaceEditor(null), primary: true));
        SetPage(page);
    }

    private void ShowBackgroundCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция предысторий", "Homebrew · Раскройте карточку, чтобы посмотреть владения и особенности."));
        AddCollection(page, BackgroundFields(_library.Backgrounds), _backgroundSort,
            (b, refresh) => OriginCard(b, b.Id == selected, "предысторию", () => ShowBackgroundEditor(b),
                () => _library.DeleteBackground(b), refresh),
            () => _library.Backgrounds.Count == 0 ? Card("Коллекция пока пуста", "Создайте первую предысторию.")
                : Card("Предыстории не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать предысторию", () => ShowBackgroundEditor(null), primary: true));
        SetPage(page);
    }

    private void ShowFeatCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция черт", "Homebrew · Раскройте карточку, чтобы посмотреть требования и преимущества."));
        AddCollection(page, FeatFields(_library.Feats), _featSort,
            (f, refresh) => OriginCard(f, f.Id == selected, "черту", () => ShowFeatEditor(f),
                () => _library.DeleteFeat(f), refresh),
            () => _library.Feats.Count == 0 ? Card("Коллекция пока пуста", "Создайте первую черту.")
                : Card("Черты не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать черту", () => ShowFeatEditor(null), primary: true));
        SetPage(page);
    }

    private Control OriginCard(CharacterOrigin item, bool expanded, string entity, Action edit, Action remove, Action refresh)
    {
        var summary = new StackPanel { Spacing = 4 };
        summary.Children.Add(new SelectableTextBlock { Text = item.Name, FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var tags = new List<string>();
        var details = new StackPanel { Spacing = 10 };
        if (item.Roll is { } roll) details.Children.Add(SpellRollButton(roll));
        details.Children.Add(OriginDescription(item));
        void Add(string label, string? text, bool formatted = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            details.Children.Add(formatted ? LabeledDescription(label, text)
                : new SelectableTextBlock { Text = $"{label} · {text}", TextWrapping = TextWrapping.Wrap });
        }
        if (item is HomebrewBackground b)
        {
            if (!string.IsNullOrWhiteSpace(b.Skills)) tags.Add(b.Skills);
            if (!string.IsNullOrWhiteSpace(b.FeatName)) tags.Add($"Черта · {b.FeatName}");
            Add("Инструменты", b.Tools);
            Add("Языки", b.Languages);
            Add("Снаряжение", b.Equipment, true);
            Add("Предметы из коллекции", string.Join(", ", b.StartingEquipment.Select(i => $"{i.Name} × {i.Quantity}")));
            Add("Умение", b.Feature, true);
            Add("Особенности личности", b.Personality, true);
            Add("Характеристики на выбор", b.Abilities);
        }
        else if (item is HomebrewRace race)
        {
            tags.Add(race.CreatureType);
            tags.Add(race.Sizes);
            tags.Add($"Скорость {race.Speed} фт.");
            if (race.Darkvision is int vision) tags.Add($"Тёмное зрение {vision} фт.");
            Add("Продолжительность жизни", race.Lifespan);
            Add("Другие виды движения", race.OtherMovement);
            Add("Расовые особенности", race.Traits, true);
            Add("Подрасы и варианты", race.Variants, true);
            Add("Языки", race.Languages);
            Add("Мировоззрение", race.Alignment);
            Add("Характеристики", race.Abilities);
            Add("Изменение характеристик", race.AbilityIncrease);
        }
        else if (item is HomebrewFeat f)
        {
            tags.Add(f.Category);
            if (f.MinimumLevel is int level) tags.Add($"Уровень {level}+");
            if (f.Repeatable) tags.Add("Можно брать несколько раз");
            Add("Требования", f.Prerequisites);
            Add("Характеристики", f.Abilities);
            Add("Изменение характеристик", f.AbilityIncrease);
        }
        if (tags.Count > 0)
            summary.Children.Add(new SelectableTextBlock { Text = string.Join(" · ", tags), Foreground = ThemeBrush("SummaryBrush"), TextWrapping = TextWrapping.Wrap });
        return HomebrewCard(summary, details, expanded, entity, edit, remove, refresh);
    }
}
