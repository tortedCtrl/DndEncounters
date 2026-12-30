namespace DndEncounters.Tests;

public class CollectionFieldsTests
{
    [Fact]
    public void OriginLanguagesUseNamesAndSeparateOptionalLanguages()
    {
        var books = OriginCatalog.Books;
        Assert.All(books.Races,r => Assert.NotEmpty(r.KnownLanguages!));
        var races = MainWindow.RaceFields(books.Races);
        var language = races.Filters.Single(f => f.Title == "Язык");
        Assert.Equal(24,language.Options.Count());
        Assert.Contains("Бездна",language.Options);
        Assert.Contains("Дварфийский",language.Options);
        language.Selected.Add("Орочий");
        Assert.Contains(races.Apply("",0,false),r => r.Name == "Полуорк");
        language.Selected.Clear();
        language.Selected.Add("Общий");
        Assert.DoesNotContain(races.Apply("",0,false),r => r.Name == "Грунг");
        var hybrid = books.Races.Single(r => r.Name == "Гибрид Симиков");
        Assert.Equal(["Общий"],hybrid.KnownLanguages!);
        Assert.Contains("Эльфийский",hybrid.LanguageOptions!);
        var backgrounds = MainWindow.BackgroundFields(books.Backgrounds);
        Assert.Equal(["Великаний","Дварфийский"],backgrounds.Filters.Single(f => f.Title == "Язык").Options.Order());
        var choice = backgrounds.Filters.Single(f => f.Title == "Язык на выбор");
        choice.Selected.Add("Бездна");
        Assert.Contains(backgrounds.Apply("",0,false),b => b.Name == "Преследуемый");
        var custom = MainWindow.RaceFields([new HomebrewRace { Languages = "Общий, Лунный, один на выбор" }]);
        Assert.Equal(["Лунный","Общий"],custom.Filters.Single(f => f.Title == "Язык").Options.Order());
    }

    [Fact]
    public void MonsterChoicesCombineAlternativesWithinAFieldAndRequireEverySelectedField()
    {
        Monster wolf = new() { Name = "Волк", Type = "Зверь", Size = "Средний", ChallengeRating = "1/4", Alignment = "Доброе" };
        Monster bat = new() { Name = "Летучая мышь", Type = "Зверь", Size = "Крошечный", ChallengeRating = "1/8" };
        Monster dragon = new() { Name = "Дракон", Type = "Дракон", Size = "Средний", ChallengeRating = "Особая", Alignment = "Злое" };
        var fields = MainWindow.MonsterFields([bat, wolf, dragon]);
        Assert.Equal(["По имени", "По опасности"], fields.SortLabels);
        Assert.Equal(["Тип", "Размер", "Опасность", "Мировоззрение"], fields.Filters.Select(f => f.Title));
        Assert.Contains("Особая", fields.Filters[2].Options);
        Assert.DoesNotContain("", fields.Filters[3].Options);
        fields.Filters[0].Selected.UnionWith(["зверь", "Дракон"]);
        fields.Filters[1].Selected.Add("Средний");
        Assert.Equal([wolf, dragon], fields.Apply("", 0, false));
        fields.Filters[2].Selected.UnionWith(["1/4", "Особая"]);
        fields.Filters[3].Selected.Add("Злое");
        Assert.Equal([dragon], fields.Apply(" ДРАК ", 0, true));
        Assert.Empty(fields.Apply("волк", 0, false));
    }

    [Fact]
    public void ChallengeUsesRuleOrderAndNameBreaksTiesInBothDirections()
    {
        var monsters = new List<Monster>
        {
            new() { Name = "Б", ChallengeRating = "1/2" }, new() { Name = "А", ChallengeRating = "1/2" },
            new() { Name = "В", ChallengeRating = "1/8" }, new() { Name = "Г", ChallengeRating = "10" },
            new() { Name = "Д", ChallengeRating = "2" }
        };
        var fields = MainWindow.MonsterFields(monsters);
        Assert.Equal(["В", "А", "Б", "Д", "Г"], fields.Apply(null, 1, false).Select(m => m.Name));
        Assert.Equal(["Г", "Д", "Б", "А", "В"], fields.Apply(null, 1, true).Select(m => m.Name));
        Assert.Equal(["Б", "А", "В", "Г", "Д"], monsters.Select(m => m.Name));
    }

    [Fact]
    public void HeroesUseNumbersAndDistinguishMissingValuesFromZero()
    {
        Hero first = new() { Name = "А", Level = 10, MaxHitPoints = 2, InitiativeBonus = -1 };
        Hero second = new() { Name = "Б", Level = 2, MaxHitPoints = 10, InitiativeBonus = 3 };
        Hero third = new() { Name = "В", MaxHitPoints = 0 };
        var fields = MainWindow.HeroFields([first, second, third]);
        Assert.Equal(["По имени", "По уровню", "По максимуму хитов", "По бонусу к инициативе"], fields.SortLabels);
        Assert.Equal([third, second, first], fields.Apply("", 1, false));
        Assert.Equal([second, first, third], fields.Apply("", 2, true));
        Assert.Equal([first, third, second], fields.Apply("", 3, false));
        Assert.Equal(["Не указано", "2", "10"], fields.Filters[0].Options);
        Assert.Equal(["-1", "+0", "+3"], fields.Filters[2].Options);
        fields.Filters[0].Selected.Add("Не указано");
        fields.Filters[1].Selected.Add("0");
        fields.Filters[2].Selected.Add("+0");
        Assert.Equal([third], fields.Apply("", 0, true));
    }

    [Fact]
    public void SpellChoicesKeepCustomEntriesAndMatchWholeParts()
    {
        HomebrewSpell first = new()
        {
            Name = "Искра", School = "Своя школа", Classes = "Бард, Свой класс",
            CastingTime = "1 действие; когда враг виден, но далеко", Level = 3, Somatic = true, Materials = "Мел",
            Concentration = true
        };
        HomebrewSpell second = new() { Name = "Свет", School = "Вызов", Classes = "Мой бард", Ritual = true };
        var fields = MainWindow.SpellFields([first, second]);
        CollectionFields<HomebrewSpell>.Filter Field(string name) => fields.Filters.Single(f => f.Title == name);
        Assert.Equal(["По имени", "По уровню", "По школе"], fields.SortLabels);
        Assert.Equal([second, first], fields.Apply("", 1, false));
        Assert.Equal([first, second], fields.Apply("", 2, true));
        Assert.Equal([first], fields.Apply(" СВОЙ КЛАСС ", 0, false));
        Assert.Equal([first], fields.Apply("школа", 0, false));
        Assert.Contains("Своя школа", Field("Школа").Options);
        Assert.Contains("Заговор", Field("Уровень").Options);
        Assert.Contains("когда враг виден, но далеко", Field("Время накладывания").Options);
        Field("Класс и подкласс").Selected.Add("Бард");
        Assert.Equal([first], fields.Apply("", 0, false));
        Field("Время накладывания").Selected.Add("когда враг виден, но далеко");
        Field("Школа").Selected.Add("Своя школа");
        Field("Уровень").Selected.Add("3 уровень");
        Field("Компоненты").Selected.UnionWith(["Вербальный", "Материальный"]);
        Field("Концентрация").Selected.Add("С концентрацией");
        Field("Ритуал").Selected.Add("Без ритуалов");
        Assert.Equal([first], fields.Apply("", 0, false));
        Field("Компоненты").Selected.Clear();
        Field("Компоненты").Selected.Add("Без компонентов");
        Assert.Empty(fields.Apply("", 0, false));
        foreach (var filter in fields.Filters.Where(f => f.Title != "Компоненты")) filter.Selected.Clear();
        Assert.Equal([second], fields.Apply("", 0, false));
    }

    [Fact]
    public void EncounterSearchUsesNameAndReflectsDeletions()
    {
        Encounter forest = new() { Name = "Лес" };
        Encounter cave = new() { Name = "Пещера" };
        var scenes = new List<Encounter> { forest, cave };
        var fields = MainWindow.EncounterFields(scenes);
        Assert.Equal(["По названию"], fields.SortLabels);
        Assert.Equal([cave, forest], fields.Apply("", 0, true));
        Assert.Equal([forest], fields.Apply(" лЕс ", 0, false));
        scenes.Remove(forest);
        Assert.Empty(fields.Apply("лес", 0, false));
    }

    [Fact]
    public void PickerAndCollectionDoNotShareSelections()
    {
        Monster[] monsters = [new() { Type = "Зверь" }];
        var fields = MainWindow.MonsterFields(monsters);
        var picker = MainWindow.MonsterFields(monsters);
        Assert.Equal(["Все типы", "Все размеры", "Любая опасность"],
            picker.Filters.Select(f => f.PickerLabel).OfType<string>());
        fields.Filters[0].Selected.Add("Дракон");
        Assert.Empty(fields.Apply("", 0, false));
        Assert.Single(picker.Apply("", 0, false));
    }
}
