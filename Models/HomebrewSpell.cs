using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class HomebrewSpell : SaveRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Dictionary<string,int> Measures { get; init; } = [];
    public int BookId { get; init; }
    public string Source { get; init; } = "";
    public string SourceUrl { get; init; } = "";
    public string EnglishName { get; init; } = "";
    public string OptionalClasses { get; init; } = "";
    public string Name { get; init; } = "";
    public int Level { get; init; }
    public string School { get; init; } = "";
    // Метка карточки не меняет правила текущей игры.
    public int? Edition { get; init; }
    public string Classes { get; init; } = "";
    public string CastingTime { get; init; } = "";
    public string Range { get; init; } = "";
    public string Duration { get; init; } = "";
    public bool Ritual { get; init; }
    public bool Concentration { get; init; }
    public bool Verbal { get; init; }
    public bool Somatic { get; init; }
    // null означает, что материальный компонент не требуется.
    public string? Materials { get; init; }
    public bool ConsumesMaterials { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Targeting? Targeting { get; init; }
    public string Target { get; init; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SelfCast? SelfCast { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EffectSet? TargetConditions { get; init; }
    public string Area { get; init; } = "";
    public string AttackOrSave { get; init; } = "";
    public string DamageOrHealing { get; init; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpellRoll? Roll { get; init; }
    public string Description { get; init; } = "";
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ArtifactPower>? Tables { get; init; }
    public List<SpellGrowth> Growth { get; init; } = [];
    public string AtHigherLevels { get; init; } = "";

    // Лист персонажа сможет читать параметры независимо от текста и его видимости.
    public IReadOnlyList<SelfEffect> EffectsForCast(bool targetIsCaster) =>
        targetIsCaster && (Target == SelfCast.TargetName || BookId > 0) && SelfCast != null ? SelfCast.Effects : [];

    public string DisplayDescription()
    {
        var text = SelfCast?.AppendTo(Description, "Эффекты на себя") ?? Description;
        return TargetConditions?.AppendTo(text,"Состояния целей") ?? text;
    }

    internal string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Введите название заклинания.";
        if (Level is < 0 or > 9) return "Выберите заговор или уровень от 1 до 9.";
        if (string.IsNullOrWhiteSpace(School)) return "Выберите школу магии.";
        if (Edition is not (null or 2014 or 2024)) return "Укажите редакцию или выберите «Без привязки».";
        if (string.IsNullOrWhiteSpace(CastingTime)) return "Укажите время накладывания.";
        if (string.IsNullOrWhiteSpace(Range)) return "Укажите дистанцию.";
        if (string.IsNullOrWhiteSpace(Duration)) return "Укажите длительность.";
        if ((Materials is not null || ConsumesMaterials) && string.IsNullOrWhiteSpace(Materials))
            return "Опишите материалы или снимите отметку «Материальный».";
        if (Tables is { Count: > 0 })
        {
            if (Tables.Any(p => p == null || p.Mode is not (ArtifactMode.Direct or ArtifactMode.Dice) ||
                p.Rows == null || p.Rows.Any(r => r == null || r.Spell != null)))
                return "Проверьте таблицы результатов заклинания.";
            if (ArtifactRules.Validate(new HomebrewMagicItem { Powers = Tables }) is {} error) return error;
        }
        if (Roll?.ValidationError() is { } rollError) return rollError;
        if (SelfCast != null)
        {
            if (BookId == 0 && Target != SelfCast.TargetName) return "Эффекты заклинателя доступны только для цели «На себя».";
            if (SelfEffects.ValidationError(SelfCast.Effects) is { } error) return error;
        }
        if (TargetConditions != null && SelfEffects.ValidationError(TargetConditions.Effects,EffectScope.Conditions) is {} problem)
            return problem;
        if (SpellScaling.Error(this) is { } scalingError) return scalingError;
        if (string.IsNullOrWhiteSpace(DisplayDescription())) return "Добавьте описание эффекта.";
        return null;
    }
}
