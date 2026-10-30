namespace DndEncounters;

public sealed class Hero
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public int? HitPoints { get; set; }
    public int? Level { get; set; }
    public int InitiativeBonus { get; set; }
    // Необязательный путь к единственному изображению героя.
    public string ImagePath { get; set; } = "";
}
