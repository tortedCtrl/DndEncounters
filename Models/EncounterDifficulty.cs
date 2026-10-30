namespace DndEncounters;

public sealed record ChallengeRecommendation(
    string ChallengeRating,
    int ProficiencyBonus,
    int ArmorClass,
    int MinimumHitPoints,
    int MaximumHitPoints,
    int AttackBonus,
    int MinimumDamagePerRound,
    int MaximumDamagePerRound,
    int SaveDc,
    int Experience);

public sealed record EncounterDifficultyResult(
    int Level,
    string Label,
    int BaseXp,
    int AdjustedXp,
    double Multiplier,
    int PartySize,
    int MonsterCount,
    int Easy,
    int Medium,
    int Hard,
    int Deadly)
{
    // Заполнение шкалы от 0 до 1: четыре равных сегмента (легко, средне, сложно, смертельно).
    // Внутри сегмента уровень растёт вместе со скорректированным опытом.
    public double Fill
    {
        get
        {
            if (Level <= 0)
                return Easy <= 0 ? 0 : 0.06 * Math.Clamp(AdjustedXp / (double)Easy, 0, 1);
            var thresholds = new[] { Easy, Medium, Hard, Deadly };
            var start = thresholds[Level - 1];
            var end = Level < 4 ? thresholds[Level] : Deadly * 1.5;
            var progress = end > start ? Math.Clamp((AdjustedXp - start) / (double)(end - start), 0, 1) : 1;
            return (Level - 1 + 0.25 + 0.75 * progress) / 4d;
        }
    }
}
