namespace DndEncounters;

public enum DamageType
{
    Bludgeoning, Piercing, Slashing, Acid, Cold, Fire, Force, Lightning,
    Necrotic, Poison, Psychic, Radiant, Thunder
}

public enum DamageModifier { Normal, Immunity, Resistance, Vulnerability }

public static class DamageTypes
{
    public static IReadOnlyList<(DamageType Type, string Name)> All { get; } =
    [
        (DamageType.Bludgeoning, "Дробящий"),
        (DamageType.Piercing, "Колющий"),
        (DamageType.Slashing, "Рубящий"),
        (DamageType.Acid, "Кислота"),
        (DamageType.Cold, "Холод"),
        (DamageType.Fire, "Огонь"),
        (DamageType.Force, "Силовое поле"),
        (DamageType.Lightning, "Электричество"),
        (DamageType.Necrotic, "Некротическая энергия"),
        (DamageType.Poison, "Яд"),
        (DamageType.Psychic, "Психический"),
        (DamageType.Radiant, "Излучение"),
        (DamageType.Thunder, "Звук")
    ];

    private static readonly Dictionary<string, DamageType> ByName =
        All.ToDictionary(entry => entry.Name, entry => entry.Type, StringComparer.OrdinalIgnoreCase);

    public static DamageType? Parse(string? name) =>
        name is not null && ByName.TryGetValue(name.Trim(), out var type) ? type : null;
}

// В старых карточках и PDF остаётся исходный текст. Для боя один раз разбираем
// только целые названия типов, без догадок о смысле дополнительных условий.
internal sealed class DamageTypeList
{
    public string Text { get; }
    private readonly HashSet<DamageType> _types = [];

    public DamageTypeList(string? text)
    {
        Text = text ?? "";
        foreach (var item in Text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries))
            if (DamageTypes.Parse(item) is { } type)
                _types.Add(type);
    }

    public bool Contains(DamageType type) => _types.Contains(type);

    public DamageTypeList With(DamageType type, bool include)
    {
        if (Contains(type) == include) return this;
        if (!include)
        {
            // Сохраняем разделение на группы и пояснения к другим типам урона.
            var groups = Text.Split(';').Select(group =>
                string.Join(",", group.Split(',').Where(item => DamageTypes.Parse(item) != type)).Trim());
            return new(string.Join("; ", groups.Where(group => group.Length > 0)));
        }

        var name = DamageTypes.All.First(entry => entry.Type == type).Name;
        return new(string.IsNullOrWhiteSpace(Text) ? name : $"{Text}, {name}");
    }
}
