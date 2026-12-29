namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewMagicItem Item(string name = "Ключ", Guid? id = null, int? charges = 3,
        string rarity = "Редкий", string recharge = "На рассвете") => new()
    {
        Id = id ?? Guid.NewGuid(), Name = name, Category = "Оружие", BaseItem = "Кинжал",
        Rarity = rarity, Weight = "1 фунт", Price = "80 зм", RequiresAttunement = true,
        AttunementCondition = "Бард", Activation = "Реакция", MaxCharges = charges, Recharge = recharge,
        Description = "Издаёт **звон**."
    };

    [Fact]
    public void MagicItemAndImageSurviveFolderSwitchAndRestart()
    {
        var item = Item();
        item.ImagePath = Path.Combine(_root.FullName, "key.png");
        File.WriteAllBytes(item.ImagePath, [1, 2, 3]);
        var library = Open().LoadLibrary();
        library.SaveMagicItem(item);
        Assert.False(Path.IsPathRooted(item.ImagePath));
        var empty = library.Store.OpenFolder(_root.CreateSubdirectory("empty").FullName);
        Assert.Empty(empty.MagicItems);
        empty.Store.OpenFolder(Data);
        var reopened = new AppDataStore(Settings).LoadLibrary();
        Assert.Empty(reopened.Store.LoadWarnings);
        var saved = Assert.Single(reopened.MagicItems);
        Assert.Equivalent(item, saved, strict: true);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(reopened.Store.ResolveImagePath(saved.ImagePath)));
    }

    [Theory]
    [InlineData(" ", 1)]
    [InlineData("Ключ", 0)]
    [InlineData("Ключ", -1)]
    [InlineData("Ключ", null)]
    public void InvalidMagicItemDoesNotReplaceOriginal(string name, int? charges)
    {
        var library = Open().LoadLibrary();
        var original = Item();
        library.SaveMagicItem(original);
        Assert.Throws<ArgumentException>(() => library.SaveMagicItem(Item(name, original.Id, charges)));
        Assert.Same(original, Assert.Single(library.MagicItems));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().MagicItems), strict: true);
    }

    [Fact]
    public void MagicItemRenameAndDeleteProtectNamesakeAndUnsupportedFile()
    {
        const string future = """{"SchemaVersion":999}""";
        var file = Write("homebrew_magic_items/Ключ.json", future);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        var first = Item();
        var second = Item(charges: null, recharge: "");
        library.SaveMagicItem(first);
        library.SaveMagicItem(second);
        library.SaveMagicItem(Item("Звон", first.Id));
        var reopened = Open().LoadLibrary();
        var edited = reopened.MagicItems.Single(i => i.Id == first.Id);
        Assert.Equal("Звон", edited.Name);
        reopened.DeleteMagicItem(edited);
        Assert.Equivalent(second, Assert.Single(Open().LoadLibrary().MagicItems), strict: true);
        Assert.Equal(future, File.ReadAllText(file));
    }

    [Fact]
    public void MagicItemPanelCombinesSearchAndFiltersAndRanksRarity()
    {
        var ring = new HomebrewMagicItem { Name = "Кольцо", Category = "Кольцо", Rarity = "Обычный" };
        var rare = Item();
        var legendary = Item("Арка", rarity: "Легендарный");
        var fields = MainWindow.MagicItemFields([legendary, rare, ring]);
        var sort = fields.SortLabels.ToList().IndexOf("По редкости");
        Assert.Equal([ring, rare, legendary], fields.Apply("", sort, false));
        fields.Filters.Single(f => f.Title == "Тип").Selected.UnionWith(["Оружие", "Кольцо"]);
        fields.Filters.Single(f => f.Title == "Настройка").Selected.Add("Нужна настройка");
        Assert.Equal([legendary, rare], fields.Apply("КИНЖАЛ", sort, true));
        Assert.DoesNotContain(ring, fields.Apply("", sort, false));
    }
}
