using System.Text.Json;
using System.Security.Cryptography;

namespace DndEncounters;

public sealed partial class AppDataStore
{
    internal void ImportCard(Library library, byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Ожидается одна карточка в файле.");
        var fields = root.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!fields.Contains("Id") || !fields.Contains("Name"))
            throw new JsonException("Нужны идентификатор и название карточки.");

        bool Has(string field) => fields.Contains(field);
        if (Has("Heroes") && Has("Monsters")) Add("encounters", library.Encounters);
        else if (Has("ChallengeRating") || Has("HitDie") && Has("Actions")) Add("monsters", library.Monsters);
        else if (Has("Sheet") || Has("HitPoints")) Add("heroes", library.Heroes);
        else if (Has("School") || Has("CastingTime")) Add("homebrew_spells", library.Spells);
        else if (Has("ToolActions") || Has("RequiredProficiency")) Add("homebrew_equipment", library.Equipment);
        else if (Has("Powers") || Has("Rarity")) Add("homebrew_magic_items", library.MagicItems);
        else if (Has("Subraces") || Has("CreatureType")) Add("homebrew_races", library.Races);
        else if (Has("StartingEquipment") || Has("FeatChoices")) Add("homebrew_backgrounds", library.Backgrounds);
        else if (Has("MinimumLevel") || Has("Repeatable")) Add("homebrew_feats", library.Feats);
        else if (Has("Profile") || Has("HitDie")) Add("homebrew_classes", library.Classes);
        else throw new JsonException("Не удалось определить категорию.");

        void Add<T>(string category, List<T> cards) where T : SaveRecord
        {
            var card = root.Deserialize<T>(_jsonOptions);
            if (card is null || InvalidRecord(card) || card is Hero { Sheet.Level: 0 })
                throw new JsonException("Некорректная карточка.");
            var (id, name) = Identity(card);
            if (id == Guid.Empty || string.IsNullOrWhiteSpace(name))
                throw new JsonException("Пустое название или идентификатор.");
            var folder = Path.Combine(DataDirectory, category);
            if (cards.Any(c => Identity(c).Id == id) || _managedFiles.GetValueOrDefault(folder)?.ContainsKey(id) == true)
                throw new IOException("Карточка с таким идентификатором уже есть.");
            var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(card, _jsonOptions));
            if (_legacyCollections.ContainsKey(folder))
                Save(category + ".json", [.. cards, card], id);
            else
            {
                Directory.CreateDirectory(folder);
                var path = AvailablePath(folder, name, id);
                WriteRecord(path, bytes, null);
                if (!_managedFiles.TryGetValue(folder, out var managed))
                    _managedFiles[folder] = managed = [];
                managed.Add(id, new StoredFile(path, name, hash, !card.HasStoredVersion));
            }
            cards.Add(card);
        }
    }
}
