using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class HomebrewClass : HomebrewOrigin
{
    public int Edition { get; init; } = 2014;
    public string Source { get; init; } = "";
    public string Profile { get; init; } = "Свой класс";
    public int? HitDie { get; init; }
    public ClassMagic? Magic { get; init; }
    public string CastingAbility { get; init; } = "";
    public string Spellcasting { get; init; } = "";
    public string Saves { get; init; } = "";
    public string Armor { get; init; } = "";
    public string Weapons { get; init; } = "";
    public string Tools { get; init; } = "";
    public string Skills { get; init; } = "";
    public string Equipment { get; init; } = "";
    public string Multiclass { get; init; } = "";
    public string SubclassTitle { get; init; } = "";
    public ClassLevel[] Levels { get; init; } = ClassLevel.EmptyProgression();
    public List<HomebrewSubclass> Subclasses { get; init; } = [];

    internal ClassProfile Template => ClassRules2014.Profiles.Single(p => p.Name == Profile);
    internal int EffectiveDie => HitDie ?? Template.HitDie;
    internal ClassMagic EffectiveMagic => Magic ?? Template.Magic;

    internal override string? ValidationError()
    {
        if (base.ValidationError() is { } error) return error;
        if (Edition != 2014 || !ClassRules2014.Profiles.Any(p => p.Name == Profile))
            return "Неизвестная редакция или тип класса.";
        if (EffectiveDie is not (4 or 6 or 8 or 10 or 12 or 20)) return "Выберите кость хитов.";
        if (!Enum.IsDefined(EffectiveMagic) || !ClassLevel.Valid(Levels)) return "Проверьте магию и развитие класса.";
        if (Subclasses == null || Subclasses.Any(s => s == null || string.IsNullOrWhiteSpace(s.Name) ||
            s.Id == Guid.Empty || s.Magic.HasValue && !Enum.IsDefined(s.Magic.Value) || !ClassLevel.Valid(s.Levels)))
            return "Укажите название каждого подкласса и проверьте его развитие.";
        if (Subclasses.DistinctBy(s => s.Id).Count() != Subclasses.Count ||
            Subclasses.DistinctBy(s => s.Name.Trim(), StringComparer.OrdinalIgnoreCase).Count() != Subclasses.Count)
            return "Названия подклассов одного класса должны различаться.";
        return null;
    }
}

public sealed class HomebrewSubclass
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string Source { get; init; } = "";
    public string Description { get; init; } = "";
    public ClassMagic? Magic { get; init; }
    public ClassLevel[] Levels { get; init; } = ClassLevel.EmptyProgression();
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; init; }
}

public sealed record ClassLevel
{
    public string Features { get; init; } = "";
    public string Description { get; init; } = "";
    public string Resources { get; init; } = "";
    public int? Cantrips { get; init; }
    public string Spells { get; init; } = "";
    // null сохраняет подсказку образца, ноль явно отключает ячейки этого круга.
    public int?[] Slots { get; init; } = new int?[9];
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; init; }

    internal static ClassLevel[] EmptyProgression() => Enumerable.Range(1, 20).Select(_ => new ClassLevel()).ToArray();
    internal static bool Valid(ClassLevel[] levels) => levels is { Length: 20 } &&
        levels.All(l => l != null && l.Cantrips is not < 0 && l.Slots is { Length: 9 } && l.Slots.All(n => n is not < 0));
    internal bool HasContent => !string.IsNullOrWhiteSpace(Features) || !string.IsNullOrWhiteSpace(Description) ||
        !string.IsNullOrWhiteSpace(Resources) || Cantrips.HasValue || !string.IsNullOrWhiteSpace(Spells) || Slots.Any(n => n.HasValue);

    internal int[] Counts(ClassMagic magic, int level)
    {
        var counts = ClassRules2014.Slots(magic, level);
        for (var i = 0; i < counts.Length; i++) counts[i] = Slots[i] ?? counts[i];
        return counts;
    }
}
