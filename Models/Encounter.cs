using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class Encounter : SaveRecord, IJsonOnDeserialized
{
    public int TeamCount { get; set; } = 2;
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public List<EncounterMember> Heroes { get; set; } = [];
    public List<EncounterMember> Monsters { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CombatState? Combat { get; set; }

    [JsonIgnore]
    public CombatState ActiveCombat => Combat ?? throw new InvalidOperationException("Бой ещё не начат.");

    // В старых файлах состав боя заменял подготовленные списки. Читаем поля
    // независимо от их порядка в JSON и не записываем их в новом формате.
    private bool _legacyStarted;
    private int _legacyRound = 1;
    private int _legacyTurn;
    [JsonInclude] private bool CombatStarted { set => _legacyStarted = value; }
    [JsonInclude] private int Round { set => _legacyRound = value; }
    [JsonInclude] private int CurrentTurn { set => _legacyTurn = value; }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (!_legacyStarted || Combat is not null) return;
        if (Heroes is null || Monsters is null || Heroes.Concat(Monsters).Any(member => member is null))
            throw new JsonException("Повреждён состав боя.");

        Combat = new CombatState { Heroes = Heroes, Monsters = Monsters, Round = _legacyRound, CurrentTurn = _legacyTurn };
        // Исходные группы неизвестны. Восстанавливаем сцену из оставшихся участников
        // без временных хитов, концентрации и уже брошенной инициативы.
        Heroes = Heroes.Select(PreparedMember).ToList();
        Monsters = Monsters.Select(PreparedMember).ToList();
    }

    private static EncounterMember PreparedMember(EncounterMember member) => new()
    {
        AdditionalData = member.AdditionalData is null ? null : new(member.AdditionalData),
        Id = member.Id,
        HeroId = member.HeroId,
        MonsterId = member.MonsterId,
        Name = member.Name,
        Count = member.Count,
        ChallengeRating = member.ChallengeRating,
        HitPoints = member.MaxHitPoints ?? member.HitPoints,
        MaxHitPoints = member.MaxHitPoints,
        InitiativeBonus = member.InitiativeBonus,
        ImagePath = member.ImagePath
    };
}

public sealed class CombatState
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; set; }
    [JsonRequired] public List<EncounterMember> Heroes { get; set; } = [];
    [JsonRequired] public List<EncounterMember> Monsters { get; set; } = [];
    public int TeamCount { get; set; } = 2;
    public int Round { get; set; } = 1;
    public int CurrentTurn { get; set; }
}
