using System.Text.Json.Serialization;

namespace DndEncounters;

public abstract class HomebrewOrigin : SaveRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Abilities { get; init; } = "";

    public virtual string DisplayDescription() => Description;

    internal virtual string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Введите название.";
        if (string.IsNullOrWhiteSpace(DisplayDescription())) return "Заполните описание.";
        return null;
    }
}

public abstract class CharacterOrigin : HomebrewOrigin
{
    public string? Title { get; init; }
    public string? Source { get; init; }
    public string? Url { get; init; }
    public int? Edition { get; init; }
    public OriginRules2014? Rules { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? KnownLanguages { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? LanguageOptions { get; init; }
    internal string Label => Source == null ? Name : $"{Name} · {Source}";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EffectSet? PermanentEffects { get; init; }

    public override string DisplayDescription() =>
        PermanentEffects?.AppendTo(Description, "Постоянные эффекты") ?? Description;

    internal override string? ValidationError()
    {
        if (Edition is not (null or 2014) || Rules?.Valid() == false)
            return "Проверьте редакцию и параметры происхождения.";
        if (PermanentEffects != null && SelfEffects.ValidationError(PermanentEffects.Effects, EffectScope.Permanent) is { } error)
            return error;
        return base.ValidationError();
    }
}

public sealed class HomebrewRace : CharacterOrigin
{
    public OriginRules2014[] Subraces { get; init; } = [];
    public string CreatureType { get; init; } = "";
    public string Sizes { get; init; } = "";
    public int? Speed { get; init; }
    public string OtherMovement { get; init; } = "";
    public int? Darkvision { get; init; }
    public string Lifespan { get; init; } = "";
    public string Traits { get; init; } = "";
    public string Variants { get; init; } = "";
    public string Languages { get; init; } = "";
    public string Alignment { get; init; } = "";
    public string AbilityIncrease { get; init; } = "";

    internal override string? ValidationError()
    {
        if (base.ValidationError() is { } error) return error;
        if (Subraces == null || Subraces.Any(v => v?.Valid() != true)) return "Проверьте варианты расы.";
        if (string.IsNullOrWhiteSpace(CreatureType)) return "Выберите тип существа.";
        if (string.IsNullOrWhiteSpace(Sizes)) return "Выберите хотя бы один размер.";
        if (Speed is null or < 0) return "Укажите скорость в футах целым числом от нуля.";
        if (Darkvision is <= 0) return "Укажите положительную дальность тёмного зрения или оставьте поле пустым.";
        return null;
    }
}

public sealed record StartingItem(Guid Id, string Name, int Quantity);

public sealed class HomebrewBackground : CharacterOrigin
{
    public bool ReferenceOnly { get; init; }
    public Guid[] FeatChoices { get; init; } = [];
    public Guid? GrantedFeat { get; init; }
    public string Skills { get; init; } = "";
    public string Tools { get; init; } = "";
    public string Languages { get; init; } = "";
    public string Equipment { get; init; } = "";
    public List<StartingItem> StartingEquipment { get; init; } = [];
    public string Feature { get; init; } = "";
    public string FeatName { get; init; } = "";
    public string Personality { get; init; } = "";

    internal override string? ValidationError()
    {
        if (base.ValidationError() is { } error) return error;
        if (FeatChoices == null || StartingEquipment == null || StartingEquipment.Any(i => i == null || i.Id == Guid.Empty || string.IsNullOrWhiteSpace(i.Name))
            || StartingEquipment.DistinctBy(i => i.Id).Count() != StartingEquipment.Count)
            return "Проверьте список начального снаряжения.";
        if (StartingEquipment.FirstOrDefault(i => i.Quantity < 1) is { } invalid)
            return $"«{invalid.Name}» · укажите количество целым числом от 1.";
        return null;
    }
}

public sealed class HomebrewFeat : CharacterOrigin
{
    public string Category { get; init; } = "";
    public int? MinimumLevel { get; init; }
    public string Prerequisites { get; init; } = "";
    public bool Repeatable { get; init; }
    public string AbilityIncrease { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SelfCast? SelfCast { get; init; }

    public override string DisplayDescription()
    {
        var text = base.DisplayDescription();
        return SelfCast?.AppendTo(text, "Эффекты на себя") ?? text;
    }

    internal override string? ValidationError()
    {
        if (SelfCast != null && SelfEffects.ValidationError(SelfCast.Effects) is { } error) return error;
        return base.ValidationError() ??
            (MinimumLevel is < 1 or > 20 ? "Укажите уровень от 1 до 20 или оставьте поле пустым." : null);
    }
}
