namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewSpell Spell(int level = 0, int? edition = null, string? materials = null,
        Guid? id = null, string name = "Светлячки") => new()
    {
        Id = id ?? Guid.NewGuid(), Name = name, Level = level, Edition = edition,
        School = "Иллюзия", Classes = "Бард, волшебник",
        CastingTime = "1 действие", Range = "30 футов", Duration = "До 1 минуты",
        Concentration = true, Ritual = true, Verbal = true, Somatic = true,
        Materials = materials, ConsumesMaterials = materials is not null,
        Target = "Точка", Area = "Сфера радиусом 5 футов",
        AttackOrSave = "Спасбросок Мудрости", DamageOrHealing = "1к4",
        Description = "В воздухе мерцают **огоньки**.\nОни гаснут на ветру.",
        AtHigherLevels = "Добавьте ещё один огонёк."
    };

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(1, 2014, "Лепесток")]
    [InlineData(9, 2024, "Янтарь стоимостью 5 зм")]
    public void SpellSurvivesRestartAndSwitchingFolders(int level, int? edition, string? materials)
    {
        var spell = Spell(level, edition, materials);
        var library = Open().LoadLibrary();
        library.SaveSpell(spell);
        var empty = library.Store.OpenFolder(Directory.CreateDirectory(Path.Combine(_root.FullName, "empty")).FullName);
        Assert.Empty(empty.Spells);
        empty.Store.OpenFolder(Data);
        var reopened = new AppDataStore(Settings).LoadLibrary();
        Assert.Empty(reopened.Store.LoadWarnings);
        Assert.Equivalent(spell, Assert.Single(reopened.Spells), strict: true);
    }

    [Theory]
    [InlineData(-1, null, null, "Имя")]
    [InlineData(10, null, null, "Имя")]
    [InlineData(1, 2020, null, "Имя")]
    [InlineData(1, 2014, "  ", "Имя")]
    [InlineData(1, 2024, null, "  ")]
    public void InvalidSpellDoesNotEnterCollection(int level, int? edition, string? materials, string name)
    {
        var library = Open().LoadLibrary();
        Assert.Throws<ArgumentException>(() => library.SaveSpell(Spell(level, edition, materials, name: name)));
        Assert.Empty(library.Spells);
        Assert.Empty(Open().LoadLibrary().Spells);
    }

    [Fact]
    public void EditingAndDeletingOneSpellKeepsNamesakeAndUnsupportedFile()
    {
        const string future = """{"SchemaVersion":999,"Name":"Светлячки"}""";
        var path = Write("homebrew_spells/Светлячки.json", future);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        var first = Spell();
        var second = Spell(level: 2);
        library.SaveSpell(first);
        library.SaveSpell(second);
        var edited = Spell(level: 3, name: "Огоньки", id: first.Id);
        library.SaveSpell(edited);
        var reopened = Open().LoadLibrary();
        Assert.Equal(2, reopened.Spells.Count);
        Assert.Equivalent(edited, reopened.Spells.Single(s => s.Id == first.Id), strict: true);
        reopened.DeleteSpell(reopened.Spells.Single(s => s.Id == first.Id));
        Assert.Equivalent(second, Assert.Single(Open().LoadLibrary().Spells), strict: true);
        Assert.Equal(future, File.ReadAllText(path));
    }

    [Fact]
    public void FailedSpellEditLeavesOriginalInMemoryAndOnDisk()
    {
        var library = Open().LoadLibrary();
        var original = Spell();
        library.SaveSpell(original);
        Directory.CreateDirectory(Path.Combine(Data, "homebrew_spells", "Занято.json"));
        var edit = Spell(id: original.Id, name: "Занято");
        Assert.ThrowsAny<IOException>(() => library.SaveSpell(edit));
        Assert.Same(original, Assert.Single(library.Spells));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().Spells), strict: true);
    }
}
