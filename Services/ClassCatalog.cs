using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

internal sealed record ClassResourceColumn(string Title, string[] Values);
internal sealed record ClassFeature(string Name, string Text, bool Optional = false);
internal sealed record ArticleBlock(string Text = "", int Heading = 0, string? Anchor = null, string[][]? Rows = null, bool Menu = false);
internal sealed record ClassLink(string Name, string Anchor, bool Optional);
internal sealed record LibrarySpell(string Name);
internal sealed record ClassSpecialization(string Name, string Anchor, string Source, Dictionary<int, string> Features,
    ArticleBlock[] Blocks, ClassMagic Magic = ClassMagic.None);

internal sealed record ClassArticle(int Edition, ClassProfile Profile, string DndSuPath, string Description,
    string Abilities, string Saves, string Proficiencies, string Skills, string Equipment, string Multiclass,
    string Subclass, ClassSpecialization[] Subclasses, Dictionary<int, ClassFeature[]> Features,
    ClassResourceColumn[] ResourceColumns, string Reference, string Attribution, ArticleBlock[] Blocks, ClassLink[][] Links)
{
    internal readonly ClassFeature Improvement = new("Повышение характеристик",
        "Увеличьте одну характеристику на 2 или две на 1, максимум до 20. При разрешении мастера вместо повышения можно взять черту.");
    internal readonly ClassFeature Choice = new(Subclass, "Выберите один подкласс.");
    internal readonly ClassFeature Upgrade = new("Умение подкласса", "Получите умение выбранного подкласса.");

    internal IEnumerable<ClassFeature> AtLevel(int level)
    {
        if (Features.TryGetValue(level, out var features))
            foreach (var feature in features) yield return feature;
        if (Profile.SubclassLevels.Contains(level))
            yield return level == Profile.SubclassLevels[0] ? Choice : Upgrade;
        if (Profile.ImprovesAt(level)) yield return Improvement;
    }

    internal ClassLevel[] Progression()
    {
        var rows = ClassLevel.EmptyProgression();
        for (var n = 1; n <= rows.Length; n++)
        {
            rows[n - 1] = new ClassLevel
            {
                Features = string.Join(" · ", AtLevel(n).Select(f => f.Name).DefaultIfEmpty("—"))
            };
        }
        return rows;
    }
}

internal static class ClassCatalog
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
    public static readonly List<string> Warnings = [];
    public static readonly IReadOnlyDictionary<string, LibrarySpell> Spells = LoadSpells();

    private static Dictionary<string, LibrarySpell> LoadSpells()
    {
        using var stream = typeof(ClassCatalog).Assembly.GetManifestResourceStream("Spells2014.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, LibrarySpell>>(stream)!;
    }
    private static readonly string Resources = OperatingSystem.IsMacOS() &&
        File.Exists(Path.Combine(AppContext.BaseDirectory, "..", "Info.plist"))
        ? Path.Combine(AppContext.BaseDirectory, "..", "Resources")
        : AppContext.BaseDirectory;
    public static readonly ClassArticle[] Articles = Load(Path.Combine(Resources, "Library", "Classes", "2014"), Warnings);

    internal static ClassArticle[] Load(string directory, List<string> warnings)
    {
        const string prefix = "Classes2014.";
        var assembly = typeof(ClassCatalog).Assembly;
        var result = new List<ClassArticle>();
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            // Встроенная копия сохраняет образцы старых персонажей даже при переносе одного exe.
            using var stream = assembly.GetManifestResourceStream(resource)!;
            var fallback = JsonSerializer.Deserialize<ClassArticle>(stream, Options)!;
            var file = resource[prefix.Length..];
            try
            {
                var article = JsonSerializer.Deserialize<ClassArticle>(File.ReadAllText(Path.Combine(directory, file)), Options);
                if (article == null || !Valid(article, fallback)) throw new JsonException();
                result.Add(article);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                warnings.Add(file);
                result.Add(fallback);
            }
        }
        return result.OrderBy(a => a.Profile.Name, StringComparer.Ordinal).ToArray();
    }

    private static bool Valid(ClassArticle item, ClassArticle fallback)
    {
        static bool Complete(ArticleBlock[]? blocks, ArticleBlock[] expected) =>
            blocks?.Length == expected.Length && blocks.Zip(expected).All(pair =>
                pair.First != null && pair.First.Anchor == pair.Second.Anchor && pair.First.Heading == pair.Second.Heading &&
                pair.First.Text != null && (pair.Second.Rows == null
                    ? pair.First.Rows == null && !string.IsNullOrWhiteSpace(pair.First.Text)
                    : pair.First.Rows?.Length == pair.Second.Rows.Length && pair.First.Rows.All(row =>
                        row?.Length == pair.Second.Rows[0].Length && row.All(value => value != null))));
        var p = item.Profile;
        return item.Edition == 2014 && item.DndSuPath == fallback.DndSuPath && p != null &&
            Complete(item.Blocks, fallback.Blocks) && item.Links is { Length: 20 } &&
            item.Links.Zip(fallback.Links).All(pair => pair.First != null && pair.First.SequenceEqual(pair.Second)) &&
            p.Name == fallback.Profile.Name && p.HitDie == fallback.Profile.HitDie && p.Magic == fallback.Profile.Magic &&
            p.CastingAbility == fallback.Profile.CastingAbility && p.SubclassLevels != null &&
            p.SubclassLevels.SequenceEqual(fallback.Profile.SubclassLevels) &&
            (p.ExtraImprovements ?? []).SequenceEqual(fallback.Profile.ExtraImprovements ?? []) &&
            item.Features is { Count: > 0 } && item.Features.All(f => f.Key is >= 1 and <= 20 &&
                f.Value is { Length: > 0 } && f.Value.All(x => x != null && !string.IsNullOrWhiteSpace(x.Name) && !string.IsNullOrWhiteSpace(x.Text))) &&
            fallback.Features.All(pair => item.Features.TryGetValue(pair.Key, out var level) &&
                pair.Value.All(expected => level.Any(f => f.Name == expected.Name && f.Optional == expected.Optional))) &&
            item.Subclasses?.Length == fallback.Subclasses.Length && item.Subclasses.All(s => s != null && !string.IsNullOrWhiteSpace(s.Name) &&
                !string.IsNullOrWhiteSpace(s.Source) && s.Features != null &&
                fallback.Subclasses.FirstOrDefault(x => x.Anchor == s.Anchor) is { } original && Complete(s.Blocks, original.Blocks) &&
                p.SubclassLevels.All(n => s.Features.TryGetValue(n, out var text) && !string.IsNullOrWhiteSpace(text))) &&
            item.Subclasses.Select(s => (s.Name, s.Anchor, s.Magic)).ToHashSet()
                .SetEquals(fallback.Subclasses.Select(s => (s.Name, s.Anchor, s.Magic))) &&
            item.ResourceColumns?.Length == fallback.ResourceColumns.Length &&
            item.ResourceColumns.Zip(fallback.ResourceColumns).All(pair => pair.First != null &&
                pair.First.Title == pair.Second.Title && pair.First.Values is { Length: 20 } &&
                pair.First.Values.All(value => !string.IsNullOrWhiteSpace(value))) &&
            new[] { item.Description, item.Abilities, item.Saves, item.Proficiencies, item.Skills, item.Equipment,
                item.Multiclass, item.Subclass, item.Reference, item.Attribution }.All(s => !string.IsNullOrWhiteSpace(s));
    }
}
