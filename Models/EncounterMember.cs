using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

// null вместо снимка означает, что сведения из библиотеки ещё не зафиксированы.
// У героя остальные поля (имя, хиты, инициатива и портрет) уже есть в EncounterMember.
public sealed record CombatSnapshot(Monster? Monster, int? HeroLevel)
{
    public bool FirstRoundPriority { get; init; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}

public sealed class EncounterMember
{
    // Каждый участник получает собственные хиты. Уровень фиксируется при входе в бой.
    public static EncounterMember FromHero(Hero hero, string? imagePath = null) => new()
    {
        HeroId = hero.Id,
        Name = hero.Name,
        MaxHitPoints = hero.MaxHitPoints,
        HitPoints = hero.MaxHitPoints,
        InitiativeBonus = hero.InitiativeBonus,
        ImagePath = imagePath ?? hero.ImagePath
    };

    public static EncounterMember FromMonster(Monster monster, string imagePath)
    {
        var hp = monster.EffectiveHitPoints;
        return new EncounterMember
        {
            MonsterId = monster.Id,
            Name = monster.Name,
            ChallengeRating = monster.ChallengeRating,
            HitPoints = hp,
            MaxHitPoints = hp,
            InitiativeBonus = monster.EffectiveInitiativeBonus,
            ImagePath = imagePath
        };
    }

    private int _team;
    public int Team { get => _team > 0 ? _team : MonsterId == null ? 1 : 2; set => _team = value; }
    public Dictionary<string,int> SaveBonuses { get; set; } = [];
    public HashSet<string> Conditions { get; set; } = [];
    public Dictionary<string,ConditionEnd> ConditionEnds { get; set; } = [];
    public Hero? BattleHero { get; set; }
    public Dictionary<int,int> UsedSlots { get; set; } = [];
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? MonsterId { get; set; }
    public Guid? HeroId { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CombatSnapshot? Snapshot { get; set; }
    public string Name { get; set; } = "";
    public string ChallengeRating { get; set; } = "0";
    public int Count { get; set; } = 1;
    public int? HitPoints { get; set; }
    public int InitiativeBonus { get; set; }
    public int Initiative { get; set; }
    public string ImagePath { get; set; } = "";
    public bool Concentrating { get; set; }
    public int? MaxHitPoints { get; set; }
    public int TempHitPoints { get; set; }
}
