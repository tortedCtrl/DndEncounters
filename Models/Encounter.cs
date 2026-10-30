namespace DndEncounters;

public sealed class Encounter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public List<EncounterMember> Heroes { get; set; } = [];
    public List<EncounterMember> Monsters { get; set; } = [];
    public bool CombatStarted { get; set; }
    public int Round { get; set; } = 1;
    public int CurrentTurn { get; set; }
}
