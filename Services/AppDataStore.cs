using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;

namespace DndEncounters;

internal sealed record EditorDraft(Guid Id, string Name, string Kind, JsonElement Data);

internal sealed record Library(AppDataStore Store, List<Monster> Monsters, List<Hero> Heroes,
    List<Encounter> Encounters, HashSet<Guid> EditorHeroIds, List<HomebrewSpell> Spells,
    List<HomebrewMagicItem> MagicItems, List<HomebrewBackground> Backgrounds, List<HomebrewFeat> Feats,
    List<HomebrewRace> Races, List<HomebrewClass> Classes, List<HomebrewEquipment> Equipment)
{
    internal IEnumerable<HomebrewSpell> AllSpells => Spells.Concat(SpellBook2014.Cards).DistinctBy(s => s.Id);
    internal List<EditorDraft> EditorDrafts { get; init; } = [];
    internal List<Hero> Drafts { get; init; } = [];

    public void SaveClass(HomebrewClass item) => SaveOrigin("homebrew_classes.json", Classes, item);
    public void DeleteClass(HomebrewClass item) => DeleteOrigin("homebrew_classes.json", Classes, item);
    public void SaveRace(HomebrewRace item) => SaveOrigin("homebrew_races.json", Races, item);
    public void DeleteRace(HomebrewRace item) => DeleteOrigin("homebrew_races.json", Races, item);
    public void SaveBackground(HomebrewBackground item) => SaveOrigin("homebrew_backgrounds.json", Backgrounds, item);
    public void SaveFeat(HomebrewFeat item) => SaveOrigin("homebrew_feats.json", Feats, item);
    public void DeleteBackground(HomebrewBackground item) => DeleteOrigin("homebrew_backgrounds.json", Backgrounds, item);
    public void DeleteFeat(HomebrewFeat item) => DeleteOrigin("homebrew_feats.json", Feats, item);

    private void SaveOrigin<T>(string file, List<T> items, T draft) where T : HomebrewOrigin
    {
        if (draft.ValidationError() is { } error) throw new ArgumentException(error);
        var updated = items.ToList();
        var index = updated.FindIndex(i => i.Id == draft.Id);
        if (index < 0) updated.Add(draft);
        else updated[index] = draft;
        Store.Save(file, updated, draft.Id);
        items.Clear();
        items.AddRange(updated);
    }

    private void DeleteOrigin<T>(string file, List<T> items, T item) where T : HomebrewOrigin
    {
        Store.Save(file, items.Where(i => i != item).ToList(), item.Id);
        items.Remove(item);
    }

    public void SaveMagicItem(HomebrewMagicItem item) => SaveItem("homebrew_magic_items.json", MagicItems, item);
    public void DeleteMagicItem(HomebrewMagicItem item) => DeleteItem("homebrew_magic_items.json", MagicItems, item);
    public void SaveEquipment(HomebrewEquipment item) => SaveItem("homebrew_equipment.json", Equipment, item);
    public void DeleteEquipment(HomebrewEquipment item) => DeleteItem("homebrew_equipment.json", Equipment, item);

    private void SaveItem<T>(string file, List<T> items, T item) where T : HomebrewItem
    {
        if (item.ValidationError() is { } error) throw new ArgumentException(error);
        var index = items.FindIndex(i => i.Id == item.Id);
        var updated = items.ToList();
        if (index < 0) updated.Add(item);
        else updated[index] = item;
        Store.Save(file, updated, item.Id);
        items.Clear();
        items.AddRange(updated);
    }

    private void DeleteItem<T>(string file, List<T> items, T item) where T : HomebrewItem
    {
        Store.Save(file, items.Where(i => i != item).ToList(), item.Id);
        items.Remove(item);
    }

    public void SaveSpell(HomebrewSpell spell)
    {
        if (spell.ValidationError() is { } error) throw new ArgumentException(error);
        var updated = Spells.ToList();
        var index = updated.FindIndex(item => item.Id == spell.Id);
        if (index < 0) updated.Add(spell);
        else updated[index] = spell;
        Store.Save("homebrew_spells.json", updated, spell.Id);
        Spells.Clear();
        Spells.AddRange(updated);
    }

    public void DeleteSpell(HomebrewSpell spell)
    {
        Store.Save("homebrew_spells.json", Spells.Where(item => item != spell).ToList(), spell.Id);
        Spells.Remove(spell);
    }

    public bool CaptureParticipants(CombatState combat) =>
        CombatRules.CaptureParticipants(combat, Heroes, Monsters, deferMissing: Store.LoadWarnings.Count > 0);

    public void ResetCombat(Encounter encounter)
    {
        if (encounter.Combat is not { } previous || !Encounters.Contains(encounter)) return;
        encounter.Combat = null;
        try
        {
            Store.Save("encounters.json", Encounters, encounter.Id);
        }
        catch
        {
            encounter.Combat = previous;
            throw;
        }
    }
}

public sealed partial class AppDataStore
{
    private readonly string _settingsDirectory;
    private string SettingsPath => Path.Combine(_settingsDirectory, "settings.json");
    internal EditorDraft CreateDraft(object card)
    {
        var (_, name) = Identity(card);
        var data = JsonSerializer.SerializeToElement(card, card.GetType(), _jsonOptions);
        return new EditorDraft(Guid.NewGuid(), string.IsNullOrWhiteSpace(name) ? "Без имени" : name,
            card.GetType().Name, data);
    }

    internal T ReadDraft<T>(EditorDraft draft) where T : class
    {
        if (typeof(T).Name != draft.Kind || draft.Data.ValueKind != JsonValueKind.Object)
            throw new JsonException("Неизвестный формат черновика.");
        var copy = System.Text.Json.Nodes.JsonNode.Parse(draft.Data.GetRawText())!.AsObject();
        copy["Id"] = Guid.NewGuid();
        return copy.Deserialize<T>(_jsonOptions) ?? throw new JsonException("Пустой черновик.");
    }

    internal System.Threading.Tasks.Task ExportCard<T>(Stream stream, T card) => JsonSerializer.SerializeAsync(stream, card, _jsonOptions);

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDirectory { get; private set; } = Path.Combine(AppContext.BaseDirectory, "Data");
    public SheetAutomation Automation { get; private set; } = new();
    public string Theme { get; private set; } = "light";
    // Учитываем только успешно прочитанные или записанные файлы этой библиотеки.
    private sealed record StoredFile(string Path, string Name, byte[] ContentHash, bool NeedsBackup);
    private readonly Dictionary<string, Dictionary<Guid, StoredFile>> _managedFiles = new();
    private readonly Dictionary<string, HashSet<Guid>> _legacyCollections = [];
    private const string MigrationInProgress = ".migrating";
    private const string MigrationMarker = ".migrated";
    public List<string> LoadWarnings { get; } = [];
    private List<Encounter>? _pendingSnapshots;
    private readonly HashSet<Guid> _pendingSnapshotIds = [];
    internal bool HasPendingSnapshots => _pendingSnapshots is not null;

    public AppDataStore() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DndEncounters")) { }

    internal AppDataStore(string settingsDirectory, string? dataDirectory = null)
    {
        _settingsDirectory = settingsDirectory;
#if MOBILE
        DataDirectory = settingsDirectory;
#else
        if (OperatingSystem.IsWindows() && !Directory.Exists(DataDirectory))
            DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DndEncounters");
        if (OperatingSystem.IsMacOS() && !Directory.Exists(DataDirectory))
            DataDirectory = settingsDirectory;
#endif
        if (dataDirectory is not null)
        {
            DataDirectory = Path.GetFullPath(dataDirectory);
            return;
        }
        try
        {
            // Keep existing installations' data when upgrading from the previous storage location.
            if (!File.Exists(SettingsPath) && new[] { "monsters.json", "heroes.json", "encounters.json" }
                .Any(name => File.Exists(Path.Combine(_settingsDirectory, name))))
                DataDirectory = _settingsDirectory;
            if (File.Exists(SettingsPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(SettingsPath));
                if (doc.RootElement.TryGetProperty("dataDirectory", out var dir) &&
                    dir.GetString() is { Length: > 0 } value) DataDirectory = value;
                if (doc.RootElement.TryGetProperty("theme", out var theme) && theme.GetString() is { } t)
                    Theme = t;
                if (doc.RootElement.TryGetProperty("automation", out var options))
                    Automation = options.Deserialize<SheetAutomation>(_jsonOptions) ?? new();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    internal Library LoadLibrary()
    {
        List<T> LoadCollection<T>(string fileName)
        {
            try { return Load<T>(fileName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                LoadWarnings.Add($"Не удалось загрузить {fileName}: {ex.Message}");
                return [];
            }
        }

        var library = new Library(this, LoadCollection<Monster>("monsters.json"), LoadCollection<Hero>("heroes.json"),
            LoadCollection<Encounter>("encounters.json"), LoadCollection<Guid>("encounter_editor_heroes.json").ToHashSet(),
            LoadCollection<HomebrewSpell>("homebrew_spells.json"),
            LoadCollection<HomebrewMagicItem>("homebrew_magic_items.json"),
            LoadCollection<HomebrewBackground>("homebrew_backgrounds.json"),
            LoadCollection<HomebrewFeat>("homebrew_feats.json"),
            LoadCollection<HomebrewRace>("homebrew_races.json"),
            LoadCollection<HomebrewClass>("homebrew_classes.json"),
            LoadCollection<HomebrewEquipment>("homebrew_equipment.json"))
        { Drafts = LoadCollection<Hero>("hero_drafts.json"), EditorDrafts = LoadCollection<EditorDraft>("editor_drafts.json") };
        // Не записываем ничего при открытии или проверке папки. Для старых боёв
        // запоминаем доступные сейчас карточки до первого изменения библиотеки.
        _pendingSnapshots = null;
        _pendingSnapshotIds.Clear();
        foreach (var encounter in library.Encounters)
        {
            if (encounter.Combat is not { } combat) continue;
            // Старые бои без собственного портрета показывали изображение из коллекции.
            foreach (var member in combat.Heroes)
                if (member.Snapshot is null && string.IsNullOrWhiteSpace(member.ImagePath) && member.HeroId is Guid id)
                    member.ImagePath = library.Heroes.FirstOrDefault(hero => hero.Id == id)?.ImagePath ?? "";
            if (library.CaptureParticipants(combat))
            {
                _pendingSnapshots = library.Encounters;
                _pendingSnapshotIds.Add(encounter.Id);
            }
        }
        return library;
    }

    internal Library OpenFolder(string path)
    {
        // Загружаем отдельно, чтобы при ошибке не менять ни библиотеку, ни список доступных для записи файлов.
        var candidate = new AppDataStore(_settingsDirectory, path);
        CheckWritable(candidate.DataDirectory);
        var library = candidate.LoadLibrary();
        if (candidate.LoadWarnings.Count > 0)
            throw new IOException(candidate.LoadWarnings[0]);
        foreach (var folder in candidate._managedFiles.Keys)
            CheckWritable(folder);

        candidate.Configure(Theme, Automation);
        return library;
    }

    private static void CheckWritable(string folder)
    {
        var probe = Path.Combine(folder, Path.GetRandomFileName());
        using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    public void Configure(string theme, SheetAutomation? automation = null)
    {
        automation ??= Automation;
        Directory.CreateDirectory(_settingsDirectory);
        var temporaryPath = Path.Combine(_settingsDirectory, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(new { dataDirectory = DataDirectory, theme, automation }, _jsonOptions));
            File.Move(temporaryPath, SettingsPath, overwrite: true);
            Theme = theme;
            Automation = automation;
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    public List<T> Load<T>(string fileName)
    {
        var legacyPath = Path.Combine(DataDirectory, fileName);
        var folder = Path.Combine(DataDirectory, FolderFor(fileName));
        _managedFiles.Remove(folder);
        _legacyCollections.Remove(folder);
        var hasLegacy = EntryExists(legacyPath);
        var interrupted = hasLegacy && EntryExists(Path.Combine(folder, MigrationInProgress));
        if (!interrupted && EntryExists(folder))
        {
            var result = new List<T>();
            var loaded = new Dictionary<Guid, StoredFile>();
            var files = Directory.GetFiles(folder, "*.json");
            foreach (var path in files.OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase))
            {
                try
                {
                    var item = JsonSerializer.Deserialize<T>(File.ReadAllText(path), _jsonOptions);
                    if (item is null || InvalidRecord(item)) throw new JsonException();
                    if (item is Hero { Sheet: null } && fileName == "hero_drafts.json" ||
                        item is Hero { Sheet.Level: 0 } && fileName == "heroes.json") throw new JsonException();
                    var (id, name) = Identity(item);
                    if (loaded.ContainsKey(id))
                    {
                        LoadWarnings.Add($"Повторяется идентификатор записи. Файл сохранён без изменений: {path}");
                        continue;
                    }
                    // Сравниваем данные после чтения, чтобы пробелы в JSON не считались правкой.
                    var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(item, _jsonOptions));
                    loaded.Add(id, new StoredFile(path, name, hash, item is SaveRecord { HasStoredVersion: false }));
                    result.Add(item);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    var reason = ex is UnsupportedSchemaException ? ex.Message : "Не удалось прочитать запись.";
                    LoadWarnings.Add($"{reason} Файл сохранён без изменений: {path}");
                }
            }
            // Даже если все записи пропущены, не подменяем их старой копией коллекции.
            if (files.Length > 0 || EntryExists(Path.Combine(folder, MigrationMarker)))
            {
                _managedFiles[folder] = loaded;
                return result;
            }
            if (!hasLegacy) _managedFiles[folder] = loaded;
        }
        if (!hasLegacy) return [];
        // Import legacy collection files on first read; the next save migrates to individual files.
        var items = JsonSerializer.Deserialize<List<T>>(File.ReadAllText(legacyPath), _jsonOptions);
        if (items is null || items.Any(item => item is null || InvalidRecord(item)))
            throw new JsonException($"Некорректная коллекция: {legacyPath}");
        if (interrupted)
        {
            LoadWarnings.Add($"Перенос прерван. Открыт исходный файл {legacyPath} только для чтения. Проверьте неполную копию в {folder}.");
            return items;
        }
        _legacyCollections[folder] = items.Select(item => Identity(item).Id).ToHashSet();
        if (Directory.Exists(folder)) _managedFiles[folder] = [];
        return items;
    }

    private static bool InvalidRecord(object item) => item switch
    {
        Hero { Sheet: { } sheet } => !sheet.Valid(),
        HomebrewSpell spell => spell.ValidationError() is not null,
        HomebrewItem itemCard => itemCard.ValidationError() is not null,
        HomebrewOrigin origin => origin.ValidationError() is not null,
        Monster m => m.Abilities is null || m.SavingThrows is null || m.Skills is null || m.ImagePaths is null
            || m.Spellcasting?.ValidationError() is not null,
        Encounter e => InvalidMembers(e.Heroes, e.Monsters) ||
            e.Combat is { } combat && InvalidMembers(combat.Heroes, combat.Monsters),
        _ => false
    };

    private static bool InvalidMembers(List<EncounterMember> heroes, List<EncounterMember> monsters) =>
        heroes is null || monsters is null || heroes.Concat(monsters)
            .Any(member => member is null || member.UsedSlots is null || member.SaveBonuses == null || member.Conditions == null ||
                member.ConditionEnds == null || member.ConditionEnds.Values.Any(e => e is not { Valid:true }) ||
                member.BattleHero is {} hero && (member.HeroId != hero.Id || hero.Sheet == null || InvalidRecord(hero)) ||
                member.Snapshot?.Monster is { } monster && InvalidRecord(monster));

    // File.Exists и Directory.Exists скрывают ошибки доступа, выдавая их за отсутствие данных.
    private static bool EntryExists(string path)
    {
        try { File.GetAttributes(path); return true; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    // items — полный состав после правки. Если передан changedId, только эта запись
    // может быть добавлена, заменена или удалена. Общий файл переносим всегда целиком.
    public void Save<T>(string fileName, List<T> items, Guid? changedId = null) =>
        SaveCore(fileName, items, changedId is Guid id ? [id] : null);

    private void SaveCore<T>(string fileName, List<T> items, HashSet<Guid>? changedIds)
    {
        var folder = Path.Combine(DataDirectory, FolderFor(fileName));
        var legacyIds = _legacyCollections.GetValueOrDefault(folder);
        var hasLegacy = EntryExists(Path.Combine(DataDirectory, fileName));
        if (hasLegacy && EntryExists(Path.Combine(folder, MigrationInProgress)))
            throw new IOException($"Незавершённый перенос. Проверьте папку {folder} перед повторной записью.");
        if (hasLegacy && legacyIds is null && !_managedFiles.ContainsKey(folder))
            throw new IOException($"Общий файл {fileName} не прочитан. Запись приостановлена, чтобы не скрыть его данные.");

        // Сначала сохраняем старые бои, пока исходные карточки ещё есть на диске.
        if (_pendingSnapshots is not null && fileName is "monsters.json" or "heroes.json")
            SaveCore("encounters.json", _pendingSnapshots, _pendingSnapshotIds);

        Directory.CreateDirectory(folder);
        var marker = Path.Combine(folder, MigrationMarker);
        if (legacyIds is not null)
        {
            if (changedIds is not null && legacyIds.Except(changedIds).Except(items.Select(item => Identity(item).Id)).Any())
                throw new IOException("Для переноса нужен полный состав старой коллекции.");
            // Сначала готовим всю коллекцию. Недописанные файлы не должны скрыть общий файл.
            if (Directory.EnumerateFiles(folder, "*.json").Any() || EntryExists(marker))
                throw new IOException("Содержимое папки изменилось. Откройте библиотеку заново.");
            var pending = Path.Combine(folder, MigrationInProgress);
            File.Open(pending, FileMode.CreateNew, FileAccess.Write).Dispose();
            var written = new Dictionary<Guid, StoredFile>();
            try
            {
                SaveFiles(folder, items, written);
                File.Move(pending, marker);
            }
            catch
            {
                foreach (var file in written.Values) File.Delete(file.Path);
                File.Delete(pending);
                throw;
            }
            _managedFiles[folder] = written;
            _legacyCollections.Remove(folder);
        }
        else
        {
            if (!_managedFiles.TryGetValue(folder, out var managed))
                _managedFiles[folder] = managed = [];
            // Перенесённые раньше коллекции тоже могут стать пустыми.
            if (hasLegacy && !EntryExists(marker))
                File.Open(marker, FileMode.CreateNew, FileAccess.Write).Dispose();
            // Снимки старых боёв могут относиться сразу к нескольким сценам.
            if (fileName == "encounters.json") changedIds?.UnionWith(_pendingSnapshotIds);
            SaveFiles(folder, items, managed, changedIds);
        }
        if (fileName == "encounters.json")
        {
            _pendingSnapshots = null;
            _pendingSnapshotIds.Clear();
        }
    }

    private void SaveFiles<T>(string folder, List<T> items, Dictionary<Guid, StoredFile> managed,
        HashSet<Guid>? changedIds = null)
    {
        var selected = new Dictionary<Guid, T>();
        foreach (var item in items)
        {
            var (id, _) = Identity(item);
            if (changedIds is not null && !changedIds.Contains(id)) continue;
            if (!selected.TryAdd(id, item))
                throw new IOException($"Повторяется идентификатор записи {id}. Коллекция не сохранена.");
        }

        foreach (var (id, item) in selected)
        {
            managed.TryGetValue(id, out var previous);
            PrepareImages(folder, id, item);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(item, _jsonOptions);
            var hash = SHA256.HashData(bytes);
            if (previous is not null && hash.AsSpan().SequenceEqual(previous.ContentHash)) continue;

            var (_, name) = Identity(item);
            var path = previous is not null && previous.Name == name
                ? previous.Path : AvailablePath(folder, name, id);
            if (previous is { NeedsBackup: true }) Backup(folder, previous.Path);

            WriteRecord(path, bytes, previous?.Path);
            managed[id] = new StoredFile(path, name, hash, false);
        }

        foreach (var id in (changedIds ?? managed.Keys.ToHashSet()).Except(selected.Keys))
        {
            if (!managed.TryGetValue(id, out var previous)) continue;
            if (previous.NeedsBackup) Backup(folder, previous.Path);
            File.Delete(previous.Path);
            managed.Remove(id);
            _missingImages.Remove((folder, id));
        }
    }

    private static (Guid Id, string Name) Identity<T>(T item) => item switch
    {
        EditorDraft draft => (draft.Id, draft.Name),
        Hero hero => (hero.Id, hero.Name ?? "Без имени"),
        HomebrewSpell spell => (spell.Id, spell.Name),
        HomebrewItem itemCard => (itemCard.Id, itemCard.Name),
        HomebrewOrigin origin => (origin.Id, origin.Name),
        Monster monster => (monster.Id, monster.Name ?? "Без имени"),
        Encounter scene => (scene.Id, scene.Name ?? "Без имени"),
        Guid id => (id, id.ToString()),
        _ => throw new IOException("Неизвестный тип записи.")
    };

    private static string AvailablePath(string folder, string name, Guid id)
    {
        var safeName = SafeFileName(name);
        var path = Path.Combine(folder, safeName + ".json");
        for (var index = 0; File.Exists(path); index++)
        {
            var extra = index == 0 ? "" : "_" + index;
            path = Path.Combine(folder, $"{safeName}_{id}{extra}.json");
        }
        return path;
    }

    private static void Backup(string folder, string path)
    {
        var backups = Directory.CreateDirectory(Path.Combine(folder, "Backups"));
        var backup = Path.Combine(backups.FullName, Path.GetFileName(path) + ".bak");
        if (EntryExists(backup)) backup = Path.Combine(backups.FullName, $"{Guid.NewGuid():N}.json.bak");
        File.Copy(path, backup);
    }

    private static void WriteRecord(string path, byte[] bytes, string? oldPath)
    {
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream) stream.Write(bytes);
            File.Move(temporary, path, overwrite: path == oldPath);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }

        if (oldPath is null || oldPath == path) return;
        // При переименовании сначала записываем новую карточку. Если старый файл
        // заблокирован, убираем только что созданную копию.
        try { File.Delete(oldPath); }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private static string FolderFor(string fileName) => Path.GetFileNameWithoutExtension(fileName) switch
    {
        "monsters" => "monsters",
        "heroes" => "heroes",
        "encounters" => "encounters",
        "encounter_editor_heroes" => "encounter_editor_heroes",
        var other => other
    };

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var safe = new string(name.Trim().Select(c => invalid.Contains(c) || c is '/' or '\\' ? '_' : c).ToArray());
        safe = safe.Trim('.', ' ');
        return string.IsNullOrWhiteSpace(safe) ? "Без имени" : safe;
    }

}
