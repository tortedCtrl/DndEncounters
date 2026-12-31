namespace DndEncounters;

public record EffectSet(bool IncludeInDescription, List<SelfEffect> Effects)
{
    internal string AppendTo(string description, string title)
    {
        if (!IncludeInDescription || Effects.Count == 0) return description;
        var generated = SelfEffects.Describe(Effects, title);
        return string.IsNullOrWhiteSpace(description) ? generated : $"{description}\n\n{generated}";
    }
}

public sealed record SelfCast(bool IncludeInDescription, List<SelfEffect> Effects)
    : EffectSet(IncludeInDescription, Effects)
{
    public const string TargetName = "На себя";
}

public enum SelfParameter
{
    ArmorClass, Damage, Healing, MaxHitPoints, TemporaryHitPoints,
    Resistance, Vulnerability, Immunity, ConditionImmunity, GainCondition, RemoveCondition,
    Ability, Size, Speed, Sense, Initiative, Proficiency, Save, Skill, AbilityCheck,
    PassivePerception, Attack, DamageBonus, SpellAttack, SpellSaveDc, Reach, Custom,
    Language, SkillProficiency, SaveProficiency, ToolProficiency, WeaponProficiency, ArmorProficiency, OtherProficiency,
    SaveAdvantage, FirstRoundPriority, SaveAdvantageVsEffect, WeaponDamageDice, SpellDamageDice, HitBonus
}

public enum SelfOperation { None, Set, Increase, Decrease }

public sealed record SelfEffect
{
    // Стабильная привязка усиления к строке, пока открыт редактор.
    internal Guid EditorRow { get; init; }
    public required SelfParameter Parameter { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ItemTrigger? When { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? OnTarget { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Targeting? Targeting { get; init; }
    public SelfOperation Operation { get; init; }
    public string? Choice { get; init; }
    public EffectAmount? Amount { get; init; }
    public DamageType[] DamageTypes { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,ConditionEnd>? ConditionEnds { get; init; }
    public string[] Conditions { get; init; } = [];
}

public sealed record EffectAmount(int Constant, string? Modifier = null, int DiceCount = 0, int DieSides = 0)
{
    // Результат броска передаёт вызывающий код. Просмотр карточки не бросает кости.
    public long Resolve(IReadOnlyDictionary<string, int> abilities, long? diceTotal = null)
    {
        var roll = diceTotal ?? 0;
        if (roll < DiceCount || roll > (long)DiceCount * DieSides)
            throw new ArgumentOutOfRangeException(nameof(diceTotal));
        return roll + Constant + (Modifier == null ? 0 : MonsterRules.AbilityModifier(abilities[Modifier]));
    }
}
