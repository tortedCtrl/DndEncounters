using System.Text.Json.Serialization;

namespace DndEncounters;

public enum ItemTrigger { Worn, Held, Carried, Attuned, Activated }
public sealed record ChargedSpell(MonsterSpell Spell, int Cost);

public sealed class HomebrewMagicItem : HomebrewItem
{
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
        if (Spells.Count > 0 && MaxCharges == null) return "Для заклинаний укажите максимум зарядов предмета.";
        foreach (var entry in Spells)
            if (entry.Cost <= 0 || entry.Cost > MaxCharges)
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
