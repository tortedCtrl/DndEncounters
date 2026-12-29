using System.Text.Json.Serialization;

namespace DndEncounters;

/// <summary>Карточка героя в коллекции. Текущее состояние хранится у участника боя.</summary>
public sealed class Hero : SaveRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    // Сохраняем прежнее имя поля в файлах героев.
    [JsonPropertyName("HitPoints")]
    public int? MaxHitPoints { get; set; }
    public int? Level { get; set; }
    public int InitiativeBonus { get; set; }
    // Необязательный путь к единственному изображению героя.
    public string ImagePath { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CharacterSheet? Sheet { get; set; }

    internal Hero CopyForEditing()
    {
        var copy = (Hero)MemberwiseClone();
        if (Sheet != null) copy.Sheet = System.Text.Json.JsonSerializer.Deserialize<CharacterSheet>(
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Sheet));
        if (AdditionalData is not null) copy.AdditionalData = new(AdditionalData);
        return copy;
    }
}
