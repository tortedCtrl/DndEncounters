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
    int Experience)
{
    public int AverageHitPoints => (MinimumHitPoints + MaximumHitPoints) / 2;
}

public sealed record EncounterDifficultyResult(
    int Level,
    string Label,
    int BaseXp,
    int AdjustedXp,
    double Multiplier,
    int PartySize,
    int MonsterCount,
    IReadOnlyList<int> Thresholds)
{
    // Каждому порогу соответствует один сегмент шкалы.
    public double Fill
    {
        get
        {
            if (Thresholds.Count == 0) return 0;
            if (Level <= 0)
                return Thresholds[0] <= 0 ? 0 : 0.06 * Math.Clamp(AdjustedXp / (double)Thresholds[0], 0, 1);
            var start = Thresholds[Level - 1];
            var end = Level < Thresholds.Count ? Thresholds[Level] : start * 1.5;
            var progress = end > start ? Math.Clamp((AdjustedXp - start) / (double)(end - start), 0, 1) : 1;
            return (Level - 1 + 0.25 + 0.75 * progress) / Thresholds.Count;
        }
    }
}
