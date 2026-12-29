namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    // Фиксированная дата выявляет даже перезапись теми же данными без задержек в тесте.
    private static DateTime MarkFile(string path)
    {
        File.SetLastWriteTimeUtc(path, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        return File.GetLastWriteTimeUtc(path);
    }

    [Fact]
    public void EditingOneHeroDoesNotAccessLockedNeighborOrCreateItsBackup()
    {
        var untouched = Write("heroes/Other.json", """{"Name":"Other","Level":3}""");
        var changed = Write("heroes/Mage.json", """{"Name":"Mage","Level":1}""");
        var time = MarkFile(untouched);
        var lib = Open().LoadLibrary();
        var mage = lib.Heroes.Single(h => h.Name == "Mage");
        mage.Level++;
        using (File.Open(untouched, FileMode.Open, FileAccess.Read, FileShare.None))
            lib.Store.Save("heroes.json", lib.Heroes, mage.Id);

        Assert.Equal(time, File.GetLastWriteTimeUtc(untouched));
        Assert.Equal(2, Open().LoadLibrary().Heroes.Single(h => h.Id == mage.Id).Level);
        Assert.True(File.Exists(changed));
        Assert.Single(Directory.GetFiles(Path.Combine(Data, "heroes", "Backups")));
    }

    [Fact]
    public void SavingUnchangedDataAfterReloadPreservesFileAndFormatting()
    {
        const string json = """{ "Name": "Mage", "Level": 5, "Custom": [1,2] }""";
        var path = Write("heroes/custom-name.json", json);
        var time = MarkFile(path);
        var lib = Open().LoadLibrary();
        lib.Store.Save("heroes.json", lib.Heroes);
        lib.Store.Save("heroes.json", lib.Heroes, lib.Heroes.Single().Id);
        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
        Assert.Equal(json, File.ReadAllText(path));
        Assert.False(Directory.Exists(Path.Combine(Data, "heroes", "Backups")));
    }

    [Fact]
    public void FullSaveDetectsNestedChangesAndUpdatesBaselineOnlyAfterWriting()
    {
        var store = Open();
        var wolf = new Monster { Name = "Wolf", Abilities = { ["Сила"] = 12 } };
        var bear = new Monster { Name = "Bear" };
        store.Save<Monster>("monsters.json", [wolf, bear]);
        var folder = Path.Combine(Data, "monsters");
        var bearPath = Path.Combine(folder, "Bear.json");
        var wolfPath = Path.Combine(folder, "Wolf.json");
        var before = MarkFile(bearPath);
        wolf.Abilities["Сила"] = 16;
        store.Save<Monster>("monsters.json", [bear, wolf]);
        var saved = MarkFile(wolfPath);
        store.Save<Monster>("monsters.json", [wolf, bear]);
        Assert.Equal(saved, File.GetLastWriteTimeUtc(wolfPath));
        Assert.Equal(before, File.GetLastWriteTimeUtc(bearPath));
        Assert.Equal(16, Open().LoadLibrary().Monsters.Single(m => m.Id == wolf.Id).Abilities["Сила"]);
    }

    [Fact]
    public void SameNameAdditionReorderRenameAndDeletionPreserveOtherFile()
    {
        var store = Open();
        var a = new Hero { Name = "Mage" };
        var b = new Hero { Name = "Mage" };
        store.Save<Hero>("heroes.json", [a], a.Id);
        store.Save<Hero>("heroes.json", [b, a], b.Id);
        var folder = Path.Combine(Data, "heroes");
        var second = Assert.Single(Directory.GetFiles(folder, "Mage_*.json"));
        var time = MarkFile(second);
        var loaded = Open().LoadLibrary();
        loaded.Heroes.Reverse();
        loaded.Store.Save("heroes.json", loaded.Heroes);
        var first = loaded.Heroes.Single(h => h.Id == a.Id);
        first.Name = "Edited";
        loaded.Store.Save("heroes.json", loaded.Heroes, a.Id);
        Assert.True(File.Exists(Path.Combine(folder, "Edited.json")));
        loaded.Heroes.Remove(first);
        loaded.Store.Save("heroes.json", loaded.Heroes, a.Id);
        Assert.Equal(time, File.GetLastWriteTimeUtc(second));
        Assert.Equal(b.Id, Assert.Single(Open().LoadLibrary().Heroes).Id);
    }

    [Fact]
    public void TurnSaveDoesNotPersistUnrelatedInMemoryEdits()
    {
        var active = new Encounter { Name = "A", Combat = new CombatState { Heroes = [new()] } };
        var other = new Encounter { Name = "B", Combat = new CombatState() };
        var store = Open();
        store.Save<Encounter>("encounters.json", [active, other]);
        var path = Path.Combine(Data, "encounters", "B.json");
        var before = MarkFile(path);
        other.ActiveCombat.Round = 33;
        CombatRules.AdvanceTurn(active.ActiveCombat);
        store.Save<Encounter>("encounters.json", [active, other], active.Id);
        var loaded = Open().LoadLibrary();
        Assert.Equal(2, loaded.Encounters.Single(e => e.Id == active.Id).ActiveCombat.Round);
        Assert.Equal(1, loaded.Encounters.Single(e => e.Id == other.Id).ActiveCombat.Round);
        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void DeletingTemplateFlushesPendingSnapshotsOnly()
    {
        var monster = new Monster { Name = "Wolf", AverageHitPoints = 20 };
        Open().Save<Monster>("monsters.json", [monster]);
        foreach (var name in new[] { "One", "Two" })
            Write($"encounters/{name}.json", $$"""
                {"Name":"{{name}}","CombatStarted":true,"Heroes":[],
                 "Monsters":[{"MonsterId":"{{monster.Id}}","Name":"Wolf","HitPoints":6}]}
                """);
        var unrelated = Write("encounters/Other.json", """{"Name":"Other"}""");
        var before = MarkFile(unrelated);
        var lib = Open().LoadLibrary();
        lib.Encounters.Single(e => e.Name == "Other").Name = "Unsaved";
        lib.Monsters.Clear();
        lib.Store.Save("monsters.json", lib.Monsters, monster.Id);

        Assert.False(lib.Store.HasPendingSnapshots);
        Assert.Equal(before, File.GetLastWriteTimeUtc(unrelated));
        var reopened = Open().LoadLibrary();
        Assert.Empty(reopened.Monsters);
        Assert.Equal(3, reopened.Encounters.Count);
        Assert.Contains(reopened.Encounters, e => e.Name == "Other");
        Assert.All(reopened.Encounters.Where(e => e.Combat is not null), scene =>
            Assert.Equal(monster.Id, scene.ActiveCombat.Monsters.Single().Snapshot!.Monster!.Id));
        Assert.Equal(2, reopened.Encounters.Count(e => e.Combat is not null));
    }

    [Fact]
    public void MissingImageWarningsBelongToTheirOwnRecords()
    {
        var store = Open();
        var one = new Hero { Name = "One", ImagePath = "missing.png" };
        var two = new Hero { Name = "Two" };
        store.Save<Hero>("heroes.json", [one, two]);
        two.Level = 3;
        store.Save<Hero>("heroes.json", [one, two], two.Id);
        Assert.Equal("missing.png", Assert.Single(store.MissingImages));
        store.Save<Hero>("heroes.json", [two], one.Id);
        Assert.Empty(store.MissingImages);
    }

    [Fact]
    public void EditorSelectionOnlyUpdatesRequestedId()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var store = Open();
        const string file = "encounter_editor_heroes.json";
        store.Save<Guid>(file, [a]);
        var path = Path.Combine(Data, "encounter_editor_heroes", $"{a}.json");
        var before = MarkFile(path);
        store.Save<Guid>(file, [b, a], b);
        Assert.True(Open().LoadLibrary().EditorHeroIds.SetEquals([a, b]));
        store.Save<Guid>(file, [a], b);
        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
        Assert.Equal(a, Assert.Single(Open().LoadLibrary().EditorHeroIds));
    }

    [Fact]
    public void FirstTargetedSaveMigratesTheEntireLegacyCollection()
    {
        Write("heroes.json", """[{"Name":"One","Level":1},{"Name":"Two","Level":2}]""");
        var lib = Open().LoadLibrary();
        var first = lib.Heroes[0];
        first.Level = 7;
        Assert.Throws<IOException>(() => lib.Store.Save<Hero>("heroes.json", [first], first.Id));
        Assert.Equal(2, Open().LoadLibrary().Heroes.Count);
        lib.Store.Save("heroes.json", lib.Heroes, first.Id);
        Assert.Equal(new int?[] { 2, 7 }, Open().LoadLibrary().Heroes.Select(h => h.Level).Order());
    }

    [Fact]
    public void RepeatedIdCannotOverwriteAnotherRecord()
    {
        var id = Guid.NewGuid();
        Write("heroes/A.json", $$"""{"Name":"A","Id":"{{id}}"}""");
        var duplicate = Write("heroes/B.json", $$"""{"Name":"B","Id":"{{id}}"}""");
        var time = MarkFile(duplicate);
        var lib = Open().LoadLibrary();
        Assert.Single(lib.Store.LoadWarnings);
        var hero = Assert.Single(lib.Heroes);
        hero.Level = 2;
        lib.Store.Save("heroes.json", lib.Heroes, id);
        Assert.Equal(time, File.GetLastWriteTimeUtc(duplicate));
    }

    [Fact]
    public void FailedRenameCanBeRetriedWithoutLosingOriginal()
    {
        var lib = Open();
        var hero = new Hero { Name = "Old" };
        lib.Save<Hero>("heroes.json", [hero]);
        var blocked = Directory.CreateDirectory(Path.Combine(Data, "heroes", "New.json"));
        hero.Name = "New";
        var error = Record.Exception(() => lib.Save<Hero>("heroes.json", [hero], hero.Id));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("Old", Open().LoadLibrary().Heroes.Single().Name);
        blocked.Delete();
        lib.Save<Hero>("heroes.json", [hero], hero.Id);
        Assert.Equal("New", Open().LoadLibrary().Heroes.Single().Name);
    }
}
