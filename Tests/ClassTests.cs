namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void ClassLibrarySearchIncludesOfficialSubclasses()
    {
        var fields = MainWindow.LibraryClassFields();
        Assert.Equal(13, fields.Apply("", 0, false).Count);
        Assert.Empty(fields.Apply("Свой класс", 0, false));
        Assert.Equal("Воин", Assert.Single(fields.Apply("Рунный рыцарь", 0, false)).Name);
        Assert.Equal("Изобретатель", Assert.Single(fields.Apply("бронник", 0, false)).Name);
        fields.Filters.Single(f => f.Title == "Кость хитов").Selected.Add("к6");
        Assert.Equal("Чародей", Assert.Single(fields.Apply("Харизма", 0, false)).Name);
    }

    [Theory]
    [InlineData(ClassMagic.Full, 1, "200000000")]
    [InlineData(ClassMagic.Full, 5, "432000000")]
    [InlineData(ClassMagic.Full, 17, "433321111")]
    [InlineData(ClassMagic.Full, 20, "433332211")]
    [InlineData(ClassMagic.Half, 1, "000000000")]
    [InlineData(ClassMagic.Artificer, 1, "200000000")]
    [InlineData(ClassMagic.Artificer, 5, "420000000")]
    [InlineData(ClassMagic.Artificer, 20, "433320000")]
    [InlineData(ClassMagic.Half, 2, "200000000")]
    [InlineData(ClassMagic.Half, 5, "420000000")]
    [InlineData(ClassMagic.Half, 20, "433320000")]
    [InlineData(ClassMagic.Third, 2, "000000000")]
    [InlineData(ClassMagic.Third, 3, "200000000")]
    [InlineData(ClassMagic.Third, 7, "420000000")]
    [InlineData(ClassMagic.Third, 19, "433100000")]
    [InlineData(ClassMagic.Pact, 1, "100000000")]
    [InlineData(ClassMagic.Pact, 3, "020000000")]
    [InlineData(ClassMagic.Pact, 11, "000030000")]
    [InlineData(ClassMagic.Pact, 17, "000040000")]
    [InlineData(ClassMagic.None, 20, "000000000")]
    public void SlotProgression2014(ClassMagic magic, int level, string counts) =>
        Assert.Equal(counts, string.Concat(ClassRules2014.Slots(magic, level)));

    [Fact]
    public void ProfilesSuggestSubclassAndImprovementsIndependently()
    {
        Assert.Equal(14, ClassRules2014.Profiles.Length);
        foreach (var p in ClassRules2014.Profiles.Skip(1))
        {
            Assert.NotEmpty(p.SubclassLevels);
            Assert.Contains(p.HitDie, new[] { 6, 8, 10, 12 });
            for (var n = 1; n <= 20; n++)
            {
                var hint = ClassRules2014.Hint(p, n);
                Assert.False(string.IsNullOrWhiteSpace(hint), $"{p.Name} · {n}");
                Assert.Equal(p.SubclassLevels.Contains(n), hint.Contains("подкласса"));
                Assert.Equal(n is 4 or 8 or 12 or 16 or 19 || p.Name == "Воин" && n is 6 or 14 || p.Name == "Плут" && n == 10,
                    hint.Contains("черта"));
            }
        }
        Assert.Equal([1, 6, 14, 18], ClassRules2014.Profiles.Single(p => p.Name == "Чародей").SubclassLevels);
        Assert.Equal([1, 2, 6, 8, 17], ClassRules2014.Profiles.Single(p => p.Name == "Жрец").SubclassLevels);
    }

    [Theory]
    [InlineData("Колдун", 11, "4", "11")]
    [InlineData("Чародей", 17, "6", "15")]
    [InlineData("Бард", 10, "4", "14")]
    [InlineData("Изобретатель", 1, "2", "0 + мод. Инт. (мин. 1)")]
    [InlineData("Изобретатель", 10, "3", "5 + мод. Инт. (мин. 1)")]
    [InlineData("Изобретатель", 14, "4", "7 + мод. Инт. (мин. 1)")]
    [InlineData("Следопыт", 20, "0", "11")]
    [InlineData("Паладин", 5, "0", "2 + мод. Хар. (мин. 1)")]
    public void SpellHintsUseTheSelectedProfile(string name, int level, string cantrips, string known)
    {
        var p = ClassRules2014.Profiles.Single(p => p.Name == name);
        Assert.Equal((cantrips, known), ClassRules2014.SpellHints(p, p.Magic, level));
        Assert.Equal(default, ClassRules2014.SpellHints(p, ClassMagic.None, level));
    }

    [Fact]
    public void ClassWithTableAndOverridesSurvivesReopeningAndDeletion()
    {
        var library = Open().LoadLibrary();
        var sub = new HomebrewSubclass { Name = "Искра", Magic = ClassMagic.Third };
        var item = new HomebrewClass
        {
            Name = "Дозорный", Description = "Защитник", Profile = "Воин", Source = "Автор",
            HitDie = 8, Saves = "Ловкость", Subclasses = [sub, new() { Name = "Клинок" }]
        };
        sub.Levels[2] = new() { Features = "Скачок", Description = TextTable.Format(TextTable.Percentile(2)) };
        item.Levels[19] = new() { Resources = "6к6", Spells = "2 + Инт", Cantrips = 1 };
        sub.Levels[2].Slots[0] = 0;
        sub.Levels[2].Slots[1] = 3;
        library.SaveClass(item);
        Assert.Empty(library.Store.OpenFolder(_root.CreateSubdirectory("empty").FullName).Classes);
        var reopened = Open().LoadLibrary();
        var copy = Assert.Single(reopened.Classes);
        Assert.Equivalent(item, copy, strict: true);
        Assert.Equal(8, copy.EffectiveDie);
        Assert.Equal(3, copy.Subclasses[0].Levels[2].Counts(ClassMagic.Third, 3).Sum());
        var fields = MainWindow.ClassFields([copy, new() { Name = "Другой", Profile = "Бард" }]);
        fields.Filters.Single(f => f.Title == "Спасброски").Selected.Add("Ловкость");
        Assert.Same(copy, Assert.Single(fields.Apply("искр", 2, false)));
        reopened.DeleteClass(copy);
        Assert.Empty(Open().LoadLibrary().Classes);
    }

    [Theory]
    [InlineData("die")]
    [InlineData("slots")]
    [InlineData("levels")]
    [InlineData("subclasses")]
    [InlineData("edition")]
    public void InvalidClassEditLeavesOriginal(string cause)
    {
        var library = Open().LoadLibrary();
        var item = new HomebrewClass { Name = "Ветер", Description = "Путь", Profile = "Бард" };
        library.SaveClass(item);
        var edited = new HomebrewClass
        {
            Id = item.Id, Name = item.Name, Description = "Правка", Profile = item.Profile,
            HitDie = cause == "die" ? 9 : 8, Edition = cause == "edition" ? 2024 : 2014,
            Levels = cause == "levels" ? [] : ClassLevel.EmptyProgression(),
            Subclasses = cause == "subclasses" ? [new() { Name = "Луч" }, new() { Name = " луч " }] : []
        };
        if (cause == "slots") edited.Levels[12].Slots[8] = -1;
        Assert.Throws<ArgumentException>(() => library.SaveClass(edited));
        Assert.Same(item, Assert.Single(library.Classes));
        Assert.Equivalent(item, Assert.Single(Open().LoadLibrary().Classes), strict: true);
    }
}
