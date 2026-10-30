using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class Monster
{
    public Guid Id { get; set; } = Guid.NewGuid();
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
    public string Vulnerabilities { get; set; } = "";
    public string Resistances { get; set; } = "";
    public string DamageImmunities { get; set; } = "";
    public string ConditionImmunities { get; set; } = "";
    public string Senses { get; set; } = "";
    public string Languages { get; set; } = "";
    public string Habitat { get; set; } = "";
    public string Traits { get; set; } = "";
    public string Actions { get; set; } = "";
    public string BonusActions { get; set; } = "";
    public string Reactions { get; set; } = "";
    public string LegendaryActions { get; set; } = "";
    public string Lair { get; set; } = "";
    public List<string> ImagePaths { get; set; } = [];
    public int? SelectedImageIndex { get; set; }

    [JsonIgnore]
    public int ProficiencyBonus => MonsterRules.RecommendationFor(ChallengeRating).ProficiencyBonus;

    [JsonIgnore]
    public int EffectiveHitPoints => AverageHitPoints ??
        (MonsterRules.RecommendationFor(ChallengeRating).MinimumHitPoints +
         MonsterRules.RecommendationFor(ChallengeRating).MaximumHitPoints) / 2;
}
