namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewRace Race(string name = "Вестник", int? speed = 30, int? vision = 60,
        string sizes = "Маленький, Средний", Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(), Name = name, Description = "Хранители леса", CreatureType = "Фея",
        Sizes = sizes, Speed = speed, Darkvision = vision, OtherMovement = "Полёт 20 фт.",
        Lifespan = "120 лет", Languages = "Общий, Сильван", Alignment = "Нейтральное",
        Traits = "**Слух**", Variants = "Лесные", Abilities = "Ловкость", AbilityIncrease = "+1"
    };

    [Fact]
    public void RaceSurvivesFolderSwitchRenameAndDeletionOfNamesake()
    {
        var library = Open().LoadLibrary();
        var original = Race();
        var second = Race(speed: 0, vision: null);
        library.SaveRace(original);
        library.SaveRace(second);
        var empty = library.Store.OpenFolder(_root.CreateSubdirectory("empty").FullName);
        Assert.Empty(empty.Races);
        empty.Store.OpenFolder(Data);
        var reopened = new AppDataStore(Settings).LoadLibrary();
        Assert.Equivalent(original, reopened.Races.Single(r => r.Id == original.Id), strict: true);
        var edited = Race("Ветер", id: original.Id);
        reopened.SaveRace(edited);
        reopened.DeleteRace(reopened.Races.Single(r => r.Id == second.Id));
        Assert.Equivalent(edited, Assert.Single(Open().LoadLibrary().Races), strict: true);
    }

    [Theory]
    [InlineData(null, 60, "Средний")]
    [InlineData(-1, null, "Средний")]
    [InlineData(30, 0, "Средний")]
    [InlineData(30, -1, "Средний")]
    [InlineData(30, 60, " ")]
    public void InvalidRaceEditKeepsOriginal(int? speed, int? vision, string sizes)
    {
        var library = Open().LoadLibrary();
        var original = Race();
        library.SaveRace(original);
        Assert.Throws<ArgumentException>(() => library.SaveRace(Race(speed: speed, vision: vision, sizes: sizes, id: original.Id)));
        Assert.Same(original, Assert.Single(library.Races));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().Races), strict: true);
    }

    [Fact]
    public void RaceFiltersCombineSizesVisionLanguageAndNumericSpeed()
    {
        var a = Race();
        var b = Race("Странник", 5, null);
        var c = Race("Великан", 40, sizes: "Большой");
        var fields = MainWindow.RaceFields([a, b, c]);
        var sort = fields.SortLabels.ToList().IndexOf("По скорости");
        Assert.Equal([b, a, c], fields.Apply("", sort, false));
        fields.Filters.Single(f => f.Title == "Размер").Selected.Add("Маленький");
        fields.Filters.Single(f => f.Title == "Тёмное зрение").Selected.Add("С тёмным зрением");
        Assert.Same(a, Assert.Single(fields.Apply("сильван", sort, true)));
    }
}
