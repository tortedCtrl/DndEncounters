namespace DndEncounters;

/// <summary>Копирование моделей (глубокие копии для редакторов и боя).</summary>
public static class ModelCloner
{
    public static Monster CloneMonster(Monster monster)
    {
        var copy = CopyMonster(monster);
        copy.Id = Guid.NewGuid();
        copy.Name += " (копия)";
        return copy;
    }

    public static Monster CopyMonster(Monster monster) => new()
    {
        AdditionalData = monster.AdditionalData is null ? null : new(monster.AdditionalData),
        Id = monster.Id,
        Name = monster.Name,
        Edition = monster.Edition, Source = monster.Source, SourceUrl = monster.SourceUrl,
        EnglishName = monster.EnglishName, HitPointText = monster.HitPointText,
        PrintedBonuses = new(monster.PrintedBonuses),
        Size = monster.Size,
        Type = monster.Type,
        Alignment = monster.Alignment,
        Description = monster.Description,
        ChallengeRating = monster.ChallengeRating,
        ArmorClass = monster.ArmorClass,
        ArmorType = monster.ArmorType,
        AverageHitPoints = monster.AverageHitPoints,
        HitDiceCount = monster.HitDiceCount,
        HitDie = monster.HitDie,
        HitPointModifier = monster.HitPointModifier,
        Abilities = new Dictionary<string, int>(monster.Abilities),
        Speed = monster.Speed,
        InitiativeBonus = monster.InitiativeBonus,
        PassivePerception = monster.PassivePerception,
        SavingThrows = monster.SavingThrows.ToList(),
        Skills = monster.Skills.ToList(),
        Vulnerabilities = monster.Vulnerabilities,
        Resistances = monster.Resistances,
        DamageImmunities = monster.DamageImmunities,
        ConditionImmunities = monster.ConditionImmunities,
        Senses = monster.Senses,
        Languages = monster.Languages,
        Habitat = monster.Habitat,
        Traits = monster.Traits,
        Spellcasting = monster.Spellcasting is { } caster
            ? caster with { Slots = new(caster.Slots), Spells = [.. caster.Spells] }
            : null,
        Actions = monster.Actions,
        BonusActions = monster.BonusActions,
        Reactions = monster.Reactions,
        LegendaryActions = monster.LegendaryActions,
        Lair = monster.Lair,
        ImagePaths = monster.ImagePaths.ToList(),
        SelectedImageIndex = monster.SelectedImageIndex
    };

    public static EncounterMember CloneMember(EncounterMember member) => new()
    {
        AdditionalData = member.AdditionalData is null ? null : new(member.AdditionalData),
        SaveBonuses = new(member.SaveBonuses), Conditions = new(member.Conditions), ConditionEnds = new(member.ConditionEnds),
        Id = member.Id, Team = member.Team, UsedSlots = new(member.UsedSlots), BattleHero = member.BattleHero?.CopyForEditing(),
        MonsterId = member.MonsterId,
        HeroId = member.HeroId,
        Snapshot = member.Snapshot is { } snapshot ? snapshot with
        {
            Monster = snapshot.Monster is { } source ? CopyMonster(source) : null,
            AdditionalData = snapshot.AdditionalData is null ? null : new(snapshot.AdditionalData)
        } : null,
        Name = member.Name,
        ChallengeRating = member.ChallengeRating,
        Count = member.Count,
        HitPoints = member.HitPoints,
        InitiativeBonus = member.InitiativeBonus,
        Initiative = member.Initiative,
        ImagePath = member.ImagePath,
        Concentrating = member.Concentrating,
        MaxHitPoints = member.MaxHitPoints,
        TempHitPoints = member.TempHitPoints
    };
}
