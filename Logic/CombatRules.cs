namespace DndEncounters;

/// <summary>Правила боя: участники, инициатива, порядок ходов.</summary>
public static class CombatRules
{
    public static int ParseDieSides(string die) =>
        int.TryParse(die.Trim().TrimStart('d', 'D'), out var sides) && sides > 0 ? sides : 8;

    public static List<EncounterMember> Combatants(Encounter encounter) =>
        encounter.Heroes.Concat(encounter.Monsters).OrderByDescending(member => member.Initiative).ToList();

    public static void RollInitiative(Encounter encounter)
    {
        foreach (var member in encounter.Heroes.Concat(encounter.Monsters))
            member.Initiative = Random.Shared.Next(1, 21) + member.InitiativeBonus;
        SortTurns(encounter);
    }

    public static void SortTurns(Encounter encounter)
    {
        encounter.Heroes = encounter.Heroes.OrderByDescending(member => member.Initiative).ToList();
        encounter.Monsters = encounter.Monsters.OrderByDescending(member => member.Initiative).ToList();
    }
}
