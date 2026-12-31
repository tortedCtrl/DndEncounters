using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class Monster : SaveRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int? Edition { get; set; }
    public string Source { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string EnglishName { get; set; } = "";
    public string HitPointText { get; set; } = "";
    public Dictionary<string,int> PrintedBonuses { get; set; } = [];
    public string Name { get; set; } = "";
    public string Size { get; set; } = "";
    public string Type { get; set; } = "";
    public string Alignment { get; set; } = "";
    public string Description { get; set; } = "";
    public string ChallengeRating { get; set; } = "0";
    public int? ArmorClass { get; set; }
    public string ArmorType { get; set; } = "";
    public int? AverageHitPoints { get; set; }
    public int? HitDiceCount { get; set; }
    public string HitDie { get; set; } = "d8";
    public int? HitPointModifier { get; set; }
    public Dictionary<string, int> Abilities { get; set; } = new();
    public string Speed { get; set; } = "";
    public int? InitiativeBonus { get; set; }
    public int? PassivePerception { get; set; }
    public List<string> SavingThrows { get; set; } = [];
    public List<string> Skills { get; set; } = [];
    private DamageTypeList _vulnerabilities = new("");
    private DamageTypeList _resistances = new("");
    private DamageTypeList _immunities = new("");
    public string Vulnerabilities { get => _vulnerabilities.Text; set => _vulnerabilities = new(value); }
    public string Resistances { get => _resistances.Text; set => _resistances = new(value); }
    public string DamageImmunities { get => _immunities.Text; set => _immunities = new(value); }
    public string ConditionImmunities { get; set; } = "";
    public string Senses { get; set; } = "";
    public string Languages { get; set; } = "";
    public string Habitat { get; set; } = "";
    public string Traits { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MonsterSpellcasting? Spellcasting { get; set; }
    public string Actions { get; set; } = "";
    public string BonusActions { get; set; } = "";
    public string Reactions { get; set; } = "";
    public string LegendaryActions { get; set; } = "";
    public string Lair { get; set; } = "";
    public List<string> ImagePaths { get; set; } = [];
    public int? SelectedImageIndex { get; set; }

    // В старой карточке один тип мог попасть сразу в несколько списков.
    public DamageModifier ModifierFor(DamageType type) =>
        _immunities.Contains(type) ? DamageModifier.Immunity :
        _resistances.Contains(type) ? DamageModifier.Resistance :
        _vulnerabilities.Contains(type) ? DamageModifier.Vulnerability : DamageModifier.Normal;

    public void SetDamageModifier(DamageType type, DamageModifier modifier)
    {
        if (ModifierFor(type) == modifier) return;
        _immunities = _immunities.With(type, modifier == DamageModifier.Immunity);
        _resistances = _resistances.With(type, modifier == DamageModifier.Resistance);
        _vulnerabilities = _vulnerabilities.With(type, modifier == DamageModifier.Vulnerability);
    }

    [JsonIgnore]
    public int ProficiencyBonus => MonsterRules.RecommendationFor(ChallengeRating).ProficiencyBonus;

    [JsonIgnore]
    public int EffectiveHitPoints => AverageHitPoints ?? MonsterRules.RecommendationFor(ChallengeRating).AverageHitPoints;

    [JsonIgnore]
    public int EffectiveInitiativeBonus =>
        MonsterRules.InitiativeBonus(Abilities.GetValueOrDefault("Ловкость", 10), InitiativeBonus);
}
