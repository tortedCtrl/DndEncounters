namespace DndEncounters;

// Карточка и снимок боя не зависят от дальнейших правок библиотеки.
public sealed record MonsterSpell(Guid Id, string Name, int Level);

public sealed record MonsterSpellcasting(int Level, string Ability, Dictionary<int, int> Slots, List<MonsterSpell> Spells)
{
    internal string? ValidationError()
    {
        if (Level is < 1 or > 20) return "Выберите уровень заклинателя от 1 до 20.";
        if (!MonsterRules.AbilityNames.Contains(Ability)) return "Выберите заклинательскую характеристику.";
        if (Slots is null || Slots.Any(pair => pair.Key is < 1 or > 9 || pair.Value <= 0))
            return "Для ячеек укажите целое положительное число или оставьте поле пустым.";
        if (Spells is null || Spells.Any(s => s is null || s.Level is < 0 or > 9 || string.IsNullOrWhiteSpace(s.Name))
            || Spells.DistinctBy(s => s.Id).Count() != Spells.Count)
            return "Проверьте список заклинаний монстра.";
        return null;
    }
}
