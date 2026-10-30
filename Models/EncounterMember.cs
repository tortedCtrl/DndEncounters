namespace DndEncounters;

public sealed class EncounterMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? MonsterId { get; set; }
    public Guid? HeroId { get; set; }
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
