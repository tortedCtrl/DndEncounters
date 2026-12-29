using System.Text.Json;

namespace DndEncounters.Tests;

// xUnit создаёт новый экземпляр для каждого теста, включая каждую строку Theory.
public sealed partial class StorageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("DndEncounters-tests-");
    private string Settings => Path.Combine(_root.FullName, "settings");
    private string Data => Path.Combine(_root.FullName, "library");
    private AppDataStore Open() => new(Settings, Data);

    private string Write(string relative, string content)
    {
        var path = Path.Combine(Data, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void LegacyHeroKeepsIdHitPointsAndUnknownFieldsAfterEditing()
    {
        const string original = """
            {"Name":"Mage","HitPoints":32,"Level":7,"Other":{"Tags":["one","two"]}}
            """;
        var path = Write("heroes/Mage.json", original);
        var library = Open().LoadLibrary();
        var hero = Assert.Single(library.Heroes);
        Assert.Equal(32, hero.MaxHitPoints);
        Assert.Equal(original, File.ReadAllText(path));
        Assert.False(Directory.Exists(Path.Combine(Data, "heroes", "Backups")));

        var draft = hero.CopyForEditing();
        draft.Level = 8;
        library.Store.Save<Hero>("heroes.json", [draft]);
        var reloaded = Assert.Single(Open().LoadLibrary().Heroes);
        Assert.Equal(hero.Id, reloaded.Id);
        Assert.Equal(8, reloaded.Level);
        Assert.Equal("two", reloaded.AdditionalData!["Other"].GetProperty("Tags")[1].GetString());
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(SaveRecord.CurrentSchemaVersion, file.RootElement.GetProperty("SchemaVersion").GetInt32());
        Assert.Equal(32, file.RootElement.GetProperty("HitPoints").GetInt32());
        Assert.Equal(original, File.ReadAllText(Path.Combine(Data, "heroes", "Backups", "Mage.json.bak")));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Name":"Mage","SchemaVersion":999}""")]
    [InlineData("""{"Name":"Mage","schemaVersion":"bad"}""")]
    public void SkippedRecordSurvivesNameCollisionAndCollectionDeletion(string unreadable)
    {
        var path = Write("heroes/Mage.json", unreadable);
        Write("heroes/Other.json", """{"Name":"Other"}""");
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        Assert.Single(library.Heroes).Name = "Mage";
        library.Store.Save("heroes.json", library.Heroes);
        Assert.Equal(unreadable, File.ReadAllText(path));
        Assert.Equal("Mage", Assert.Single(Open().LoadLibrary().Heroes).Name);
        library.Store.Save<Hero>("heroes.json", []);
        Assert.Equal(unreadable, File.ReadAllText(path));
        Assert.Empty(Open().LoadLibrary().Heroes);
    }

    [Fact]
    public void MigratedCollectionDoesNotResurrectDeletedHeroes()
    {
        const string original = """[{"Name":"Mage"},{"Name":"Mage"}]""";
        var path = Write("heroes.json", original);
        var library = Open().LoadLibrary();
        Assert.Equal(2, library.Heroes.Count);
        library.Store.Save("heroes.json", library.Heroes);
        var migrated = Open().LoadLibrary();
        Assert.Equal(library.Heroes.Select(h => h.Id).Order(), migrated.Heroes.Select(h => h.Id).Order());
        migrated.Store.Save<Hero>("heroes.json", []);
        Assert.Empty(Open().LoadLibrary().Heroes);
        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public void InterruptedMigrationUsesCompleteCollectionReadOnly()
    {
        Write("heroes.json", """[{"Name":"One"},{"Name":"Two"}]""");
        Write("heroes/.migrating", "");
        var partial = Write("heroes/One.json", """{"Name":"One"}""");
        var library = Open().LoadLibrary();
        Assert.Equal(2, library.Heroes.Count);
        Assert.Single(library.Store.LoadWarnings);
        Assert.Throws<IOException>(() => library.Store.Save<Hero>("heroes.json", []));
        Assert.True(File.Exists(partial));
    }

    [Fact]
    public void FailedMigrationRollsBackNewFilesAndCanBeRetried()
    {
        Write("heroes.json", """[{"Name":"One"},{"Name":"Two"}]""");
        var library = Open().LoadLibrary();
        // Занимаем путь второй записи каталогом. Работает и без блокировки файлов ОС.
        var collision = Directory.CreateDirectory(Path.Combine(Data, "heroes", "Two.json"));
        var error = Record.Exception(() => library.Store.Save("heroes.json", library.Heroes));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Empty(Directory.GetFiles(Path.Combine(Data, "heroes")));
        Assert.Equal(2, Open().LoadLibrary().Heroes.Count);
        collision.Delete();
        library.Store.Save("heroes.json", library.Heroes);
        Assert.Equal(2, Open().LoadLibrary().Heroes.Count);
    }

    [Fact]
    public void FailedFolderSwitchKeepsSettingsAndWritesInOriginalLibrary()
    {
        Write("heroes/One.json", """{"Name":"One"}""");
        var active = Open().OpenFolder(Data);
        var other = Directory.CreateDirectory(Path.Combine(_root.FullName, "other")).FullName;
        var broken = Path.Combine(other, "heroes.json");
        File.WriteAllText(broken, "[null]");
        Assert.Throws<IOException>(() => active.Store.OpenFolder(other));
        active.Heroes.Single().Level = 4;
        active.Store.Save("heroes.json", active.Heroes);
        var restart = new AppDataStore(Settings);
        Assert.Equal(Data, restart.DataDirectory);
        Assert.Equal(4, Assert.Single(restart.LoadLibrary().Heroes).Level);
        Assert.Equal("[null]", File.ReadAllText(broken));
    }

    [Fact]
    public void OldBattlePreservesTurnAndDamageUntilExplicitReset()
    {
        var path = Write("encounters/Old.json", """
            {"Name":"Old","CombatStarted":true,"Round":5,"CurrentTurn":1,
             "Heroes":[{"Name":"Mage","Initiative":18,"HitPoints":3,"MaxHitPoints":30,
                        "TempHitPoints":4,"Concentrating":true,"Snapshot":{"HeroLevel":8,"Extra":7}}],
             "Monsters":[{"Name":"Wolf","Initiative":4,"HitPoints":0,"MaxHitPoints":10}]}
            """);
        var library = Open().LoadLibrary();
        var scene = Assert.Single(library.Encounters);
        Assert.Equal(30, scene.Heroes.Single().HitPoints);
        Assert.False(scene.Heroes.Single().Concentrating);
        Assert.Equal(0, scene.Heroes.Single().TempHitPoints);
        Assert.Contains("CombatStarted", File.ReadAllText(path));
        library.Store.Save("encounters.json", library.Encounters);

        var reopened = Open().LoadLibrary();
        var saved = Assert.Single(reopened.Encounters);
        Assert.False(CombatRules.PrepareCombat(saved));
        var combat = saved.ActiveCombat;
        Assert.Equal((5, 1), (combat.Round, combat.CurrentTurn));
        var mage = Assert.Single(combat.Heroes);
        Assert.Equal(3, mage.HitPoints);
        Assert.Equal(4, mage.TempHitPoints);
        Assert.True(mage.Concentrating);
        Assert.Equal(7, mage.Snapshot!.AdditionalData!["Extra"].GetInt32());
        Assert.Equal(0, Assert.Single(combat.Monsters).HitPoints);
        reopened.ResetCombat(saved);
        var reset = Assert.Single(Open().LoadLibrary().Encounters);
        Assert.Null(reset.Combat);
        Assert.Equal(10, reset.Monsters.Single().HitPoints);
        Assert.Equal(30, reset.Heroes.Single().HitPoints);
    }

    [Fact]
    public void FailedResetRestoresBattleInMemory()
    {
        Write("encounters/Scene.json", """{"Name":"Scene","Combat":{"Heroes":[],"Monsters":[],"Round":8}}""");
        Write("encounters/Backups", "blocked");
        var library = Open().LoadLibrary();
        var scene = Assert.Single(library.Encounters);
        var before = scene.ActiveCombat;
        Assert.ThrowsAny<IOException>(() => library.ResetCombat(scene));
        Assert.Same(before, scene.Combat);
        Assert.Equal(8, Open().LoadLibrary().Encounters.Single().ActiveCombat.Round);
    }

    [Fact]
    public void IncompatibleSharedFileCannotBeHiddenByANewCollection()
    {
        const string original = """[{"Name":"One"},{"Name":"Two","SchemaVersion":999}]""";
        var path = Write("heroes.json", original);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        Assert.Empty(library.Heroes);
        Assert.Throws<IOException>(() => library.Store.Save<Hero>("heroes.json", [new Hero { Name = "Three" }]));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.False(Directory.Exists(Path.Combine(Data, "heroes")));
    }

    [Fact]
    public void OldBattleKeepsItsMonsterWhenTemplateIsDeletedBeforeFirstCombatSave()
    {
        var monster = new Monster { Name = "Wolf", Resistances = "Холод", AverageHitPoints = 23 };
        Open().Save<Monster>("monsters.json", [monster]);
        Write("encounters/Old.json", $$"""
            {"Name":"Old","CombatStarted":true,"Heroes":[],
             "Monsters":[{"Name":"Wolf","MonsterId":"{{monster.Id}}","HitPoints":6}]}
            """);
        var library = Open().LoadLibrary();
        Assert.True(library.Store.HasPendingSnapshots);
        library.Monsters.Clear();
        library.Store.Save("monsters.json", library.Monsters);
        var reopened = Open().LoadLibrary();
        Assert.Empty(reopened.Monsters);
        var wolf = Assert.Single(reopened.Encounters.Single().ActiveCombat.Monsters);
        Assert.Equal(6, wolf.HitPoints);
        Assert.Equal(23, wolf.MaxHitPoints);
        Assert.Equal(DamageModifier.Resistance, wolf.Snapshot!.Monster!.ModifierFor(DamageType.Cold));
    }

    [Fact]
    public void SwitchingToEmptyFolderDoesNotTransferCardsOrEditorSelection()
    {
        var store = Open();
        var hero = new Hero { Name = "Mage" };
        store.Save<Hero>("heroes.json", [hero]);
        store.Save<Guid>("encounter_editor_heroes.json", [hero.Id]);
        store.Save<Monster>("monsters.json", [new Monster { Name = "Wolf" }]);
        store.Save<Encounter>("encounters.json", [new Encounter { Name = "Scene" }]);
        var active = store.OpenFolder(Data);
        var empty = Directory.CreateDirectory(Path.Combine(_root.FullName, "empty"));
        var switched = active.Store.OpenFolder(empty.FullName);
        Assert.Empty(switched.Heroes);
        Assert.Empty(switched.EditorHeroIds);
        Assert.Empty(switched.Monsters);
        Assert.Empty(switched.Encounters);
        Assert.Empty(empty.EnumerateFileSystemInfos());
        var restored = switched.Store.OpenFolder(Data);
        Assert.Equal(hero.Id, Assert.Single(restored.EditorHeroIds));
        Assert.Equal(hero.Id, Assert.Single(restored.Heroes).Id);
        Assert.Single(restored.Monsters);
        Assert.Single(restored.Encounters);
    }

    [Fact]
    public void MissingPortraitKeepsItsReferenceAndCanBeCopiedOnRetry()
    {
        var source = Path.Combine(_root.FullName, "missing.png");
        var hero = new Hero { Name = "Mage", ImagePath = source };
        var store = Open();
        store.Save<Hero>("heroes.json", [hero]);
        Assert.Contains(source, store.MissingImages);
        Assert.Equal(source, Open().LoadLibrary().Heroes.Single().ImagePath);
        File.WriteAllBytes(source, [4, 5]);
        store.Save<Hero>("heroes.json", [hero]);
        Assert.Empty(store.MissingImages);
        File.Delete(source);
        var reloaded = Open().LoadLibrary().Heroes.Single();
        Assert.False(Path.IsPathRooted(reloaded.ImagePath));
        Assert.Equal(new byte[] { 4, 5 }, File.ReadAllBytes(store.ResolveImagePath(reloaded.ImagePath)));
    }

    [Fact]
    public void MovingLibraryPreservesDistinctPortraitsAndCombatSnapshot()
    {
        var store = Open();
        var first = Path.Combine(_root.FullName, "portrait.png");
        var second = Path.Combine(Directory.CreateDirectory(Path.Combine(_root.FullName, "other")).FullName, "portrait.png");
        // Хранилище копирует файлы побайтно. Декодирование изображений выполняет интерфейс.
        File.WriteAllBytes(first, [1, 2]);
        File.WriteAllBytes(second, [3, 4]);
        var portrait = store.ImportImage(first);
        Assert.Equal(portrait, store.ImportImage(first));
        Assert.False(Path.IsPathRooted(portrait));
        var monster = new Monster { Name = "Wolf", ImagePaths = [second] };
        var scene = new Encounter { Name = "Scene", Monsters = [EncounterMember.FromMonster(monster, portrait)] };
        CombatRules.PrepareCombat(scene);
        CombatRules.CaptureParticipants(scene.ActiveCombat, [], [monster]);
        store.Save<Encounter>("encounters.json", [scene]);
        File.Delete(first);
        File.Delete(second);
        var moved = Path.Combine(_root.FullName, "moved");
        Directory.Move(Data, moved);
        var library = store.OpenFolder(moved);
        var wolf = Assert.Single(library.Encounters.Single().ActiveCombat.Monsters);
        var snapshotPath = Assert.Single(wolf.Snapshot!.Monster!.ImagePaths);
        Assert.NotEqual(wolf.ImagePath, snapshotPath);
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(library.Store.ResolveImagePath(wolf.ImagePath)));
        Assert.Equal(new byte[] { 3, 4 }, File.ReadAllBytes(library.Store.ResolveImagePath(snapshotPath)));
        Assert.Empty(library.Store.ResolveImagePath("../portrait.png"));
    }
}
