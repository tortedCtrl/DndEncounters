using System.Text.Json.Serialization;

namespace DndEncounters;

public enum ItemTrigger { Worn, Held, Carried, Attuned, Activated }
public sealed record ChargedSpell(MonsterSpell Spell, int Cost)
{
    public string? RequiredPlane { get; init; }
    public bool OncePerDawn { get; init; }
    public int RequiresSpell { get; init; }
    public bool NoConcentration { get; init; }
    public int? Rank { get; init; }
}

public sealed record MagicForm(Guid Id, string Title, string Rarity, List<SelfEffect> Effects,
    Dictionary<string,int>? Minimum = null, int WeaponBonus = 0, string? CappedAbility = null);

public sealed record MagicRule(int Line, string Trigger, int? Difficulty = null, string? Save = null,
    int? Distance = null, int? Seconds = null, int? Cost = null, int? Uses = null, EffectAmount[]? Rolls = null);

public sealed class HomebrewMagicItem : HomebrewItem
{
    public int? Edition { get; init; }
    public string? Source { get; init; }
    public string? SourceUrl { get; init; }
    public string? EnglishName { get; init; }
    public string? Header { get; init; }
    public string[] RequiredClasses { get; init; } = [];
    public int? ItemDc { get; init; }
    public int Number { get; init; }
    public MagicRule[] Rules { get; init; } = [];
    public MagicForm[] Forms { get; init; } = [];
    public string[] Bases { get; init; } = [];
    public int[] References { get; init; } = [];
    public int GrantedSpell { get; init; }
    public bool Consumable { get; init; }
    public bool WearToCast { get; init; }
    public int WornHitPoints { get; init; }
    public int HitPointsPerLevel { get; init; }
    public bool HitPointsWhileAttuned { get; init; }
    public bool FullDexterity { get; init; }
    public bool NegateCritical { get; init; }
    public int BowDamage { get; init; }
    public int WeaponBonus { get; init; }
    public int UnarmoredBase { get; init; }
    public bool UnarmoredOnly { get; init; }
    public string? MatchSpeed { get; init; }
    public string? CappedAbility { get; init; }
    public Dictionary<string,int> Minimum { get; init; } = [];
    public EffectAmount? Recovery { get; init; }

    public List<ArtifactPower> Powers { get; set; } = [];
    public int ChargeLifetimeSeconds { get; set; }
}

public sealed record ToolAction(string Name, int? Difficulty);

public sealed class HomebrewEquipment : HomebrewItem
{
    public int? Edition { get; init; }
    public string? Source { get; init; }
    public string RequiredProficiency { get; set; } = "";
    public bool Tool { get; init; }
    public ToolAction[] ToolActions { get; init; } = [];
    public string Properties { get; set; } = "";
    public string Range { get; set; } = "";
    public string Capacity { get; set; } = "";
    public string ArmorClass { get; set; } = "";
}

public abstract class HomebrewItem : SaveRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string BaseItem { get; init; } = "";
    public string Rarity { get; init; } = "";
    public bool RequiresAttunement { get; init; }
    public string AttunementCondition { get; init; } = "";
    public string Activation { get; init; } = "";
    public int? MaxCharges { get; init; }
    public string Recharge { get; init; } = "";
    public string Weight { get; init; } = "";
    public string Price { get; init; } = "";
    public string Description { get; init; } = "";
    public string ImagePath { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpellRoll? Roll { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EffectSet? Effects { get; init; }
    public List<ChargedSpell> Spells { get; init; } = [];

    public string DisplayDescription() => Effects?.AppendTo(Description, "Эффекты предмета") ?? Description;

    // Вызов для предмета в инвентаре. Разовые эффекты выдаются отдельно от постоянных.
    public IReadOnlyList<SelfEffect> EquippedEffects(bool worn, bool held, bool attuned) =>
        RequiresAttunement && !attuned || Effects == null ? [] :
        Effects.Effects.Where(e => e.When switch
        {
            ItemTrigger.Worn => worn,
            ItemTrigger.Held => held,
            ItemTrigger.Carried => true,
            ItemTrigger.Attuned => attuned,
            _ => false
        }).ToArray();

    public IReadOnlyList<SelfEffect> ActivationEffects(bool attuned) =>
        RequiresAttunement && !attuned || Effects == null ? [] :
        Effects.Effects.Where(e => e.When == ItemTrigger.Activated).ToArray();

    internal string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Введите название предмета.";
        if (string.IsNullOrWhiteSpace(Category)) return "Выберите тип предмета.";
        if (this is HomebrewMagicItem && string.IsNullOrWhiteSpace(Rarity)) return "Выберите редкость предмета.";
        if (Roll?.ValidationError() is { } rollError) return rollError;
        if (MaxCharges is <= 0) return "Количество зарядов должно быть положительным целым числом.";
        if (MaxCharges is null && !string.IsNullOrWhiteSpace(Recharge))
            return "Для восстановления зарядов укажите их максимальное количество.";
        if (Spells == null || Spells.Any(s => s?.Spell == null || s.Spell.Id == Guid.Empty ||
            s.Spell.Level is < 0 or > 9 || string.IsNullOrWhiteSpace(s.Spell.Name)) ||
            Spells.DistinctBy(s => s.Spell.Id).Count() != Spells.Count)
            return "Проверьте список заклинаний предмета.";
        if (Spells.Any(e => e.Cost > 0) && MaxCharges == null) return "Для заклинаний укажите максимум зарядов предмета.";
        foreach (var entry in Spells)
            if (entry.Cost < 0 || entry.Cost == 0 && this is not HomebrewMagicItem { Edition:2014 } || entry.Cost > MaxCharges)
                return $"«{entry.Spell.Name}» · укажите расход от 1 до {MaxCharges} зарядов.";
        if (Effects != null)
        {
            if (SelfEffects.ValidationError(Effects.Effects, EffectScope.Item) is { } error) return error;
            if (!RequiresAttunement && Effects.Effects.Any(e => e.When == ItemTrigger.Attuned))
                return "Для эффекта «Пока настроено» отметьте «Требуется настройка» или измените условие действия.";
        }
        if (this is HomebrewMagicItem magic)
        {
            if (ArtifactRules.Validate(magic) is { } error) return error;
            if (string.IsNullOrWhiteSpace(DisplayDescription()) && Spells.Count == 0 && magic.Powers.Count == 0)
                return "Опишите свойства предмета.";
        }
        return null;
    }
}
