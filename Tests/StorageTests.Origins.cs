namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void OriginsSurviveFolderSwitchAndBackgroundKeepsFeatName()
    {
        var library = Open().LoadLibrary();
        var feat = new HomebrewFeat
        {
            Name = "Следопыт", Category = "Происхождение", MinimumLevel = 2, Repeatable = true,
            Abilities = "Сила, Ловкость", AbilityIncrease = "+1", Prerequisites = "Выживание", Description = "Бонус"
        };
        var background = new HomebrewBackground
        {
            Name = feat.Name, FeatName = feat.Name, Description = "Описание", Skills = "Атлетика, Выживание",
            Abilities = "Сила, Мудрость", Languages = "Эльфийский", Tools = "Карта", Equipment = "Рюкзак",
            Feature = "Знание леса", Personality = "Любопытство"
        };
        library.SaveFeat(feat);
        library.SaveBackground(background);
        var empty = library.Store.OpenFolder(_root.CreateSubdirectory("empty").FullName);
        Assert.Empty(empty.Backgrounds);
        Assert.Empty(empty.Feats);
        empty.Store.OpenFolder(Data);
        var reopened = new AppDataStore(Settings).LoadLibrary();
        var loaded = Assert.Single(reopened.Feats);
        Assert.Equivalent(feat, loaded, strict: true);
        reopened.DeleteFeat(loaded);
        Assert.Empty(Open().LoadLibrary().Feats);
        Assert.Equivalent(background, Assert.Single(Open().LoadLibrary().Backgrounds), strict: true);
    }

    [Theory]
    [InlineData(" ", "Описание", 1)]
    [InlineData("Имя", "", null)]
    [InlineData("Имя", "Описание", 0)]
    [InlineData("Имя", "Описание", 21)]
    public void InvalidFeatCannotReplaceOriginal(string name, string text, int? level)
    {
        var library = Open().LoadLibrary();
        var original = new HomebrewFeat { Name = "Огонь", Description = "Свет" };
        library.SaveFeat(original);
        Assert.Throws<ArgumentException>(() => library.SaveFeat(new HomebrewFeat
            { Id = original.Id, Name = name, Description = text, MinimumLevel = level }));
        Assert.Same(original, Assert.Single(library.Feats));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().Feats), strict: true);
    }

    [Fact]
    public void BackgroundRenameAndDeletionProtectOtherFiles()
    {
        const string future = """{"SchemaVersion":999}""";
        var file = Write("homebrew_backgrounds/Моряк.json", future);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        var first = new HomebrewBackground { Name = "Моряк", Description = "Первый" };
        var second = new HomebrewBackground { Name = "Моряк", Description = "Второй" };
        library.SaveBackground(first);
        library.SaveBackground(second);
        library.SaveBackground(new HomebrewBackground { Id = first.Id, Name = "Капитан", Description = "Правка" });
        var reopened = Open().LoadLibrary();
        var edited = reopened.Backgrounds.Single(b => b.Id == first.Id);
        Assert.Equal("Капитан", edited.Name);
        reopened.DeleteBackground(edited);
        Assert.Equivalent(second, Assert.Single(Open().LoadLibrary().Backgrounds), strict: true);
        Assert.Equal(future, File.ReadAllText(file));
    }

    [Fact]
    public void OriginCollectionsCombineSearchFiltersAndRanking()
    {
        var a = new HomebrewBackground { Name = "А", Skills = "Акробатика, Анализ", FeatName = "Зоркость" };
        var backgrounds = MainWindow.BackgroundFields([a, new HomebrewBackground { Name = "Б", FeatName = "Зоркость" }]);
        backgrounds.Filters.Single(f => f.Title == "Навыки").Selected.Add("Анализ");
        Assert.Same(a, Assert.Single(backgrounds.Apply("ЗОРК", 0, false)));
        var f1 = new HomebrewFeat { Name = "А", MinimumLevel = 12, Repeatable = true };
        var f2 = new HomebrewFeat { Name = "Б", MinimumLevel = 4 };
        var feats = MainWindow.FeatFields([f1, f2]);
        var mode = feats.SortLabels.ToList().IndexOf("По уровню");
        Assert.Equal([f2, f1], feats.Apply("", mode, false));
        feats.Filters.Single(f => f.Title == "Повторный выбор").Selected.Add("Можно повторять");
        Assert.Same(f1, Assert.Single(feats.Apply("", mode, false)));
    }
}
