namespace DndEncounters;

/// <summary>Таблицы и расчёты действующей редакции D&D 2014.</summary>
internal static class Rules2014
{
    public const string MonsterSource = "DMG 2014, стр. 274";
    public const string DifficultyDescription = "Расчёт по правилам DMG 2014: пороги опыта героев и множитель числа монстров.";
    public const string ConcentrationDescription =
        "СЛ равна 10 или половине полученного урона (с округлением вниз), в зависимости от того, что больше.";

    // https://www.dndbeyond.com/sources/dnd/basic-rules-2014/spellcasting
    public static int ConcentrationDifficulty(int damage) => Math.Max(10, damage / 2);

    public static (int SaveDc, int AttackBonus) SpellcastingBonuses(int abilityScore, int proficiencyBonus)
    {
        var attack = MonsterRules.AbilityModifier(abilityScore) + proficiencyBonus;
        return (8 + attack, attack);
    }

    // Ориентиры DMG 2014, стр. 274. Для опасности 0 КД, бонус атаки и СЛ — верхние границы.
    // Опасность, КД, хиты (мин./макс.), атака, урон за раунд (мин./макс.), СЛ.
    private static readonly ChallengeRecommendation[] Recommendations =
    [
        R("0", 13, 1, 6, 3, 0, 1, 13),
        R("1/8", 13, 7, 35, 3, 2, 3, 13),
        R("1/4", 13, 36, 49, 3, 4, 5, 13),
        R("1/2", 13, 50, 70, 3, 6, 8, 13),
        R("1", 13, 71, 85, 3, 9, 14, 13),
        R("2", 13, 86, 100, 3, 15, 20, 13),
        R("3", 13, 101, 115, 4, 21, 26, 13),
        R("4", 14, 116, 130, 5, 27, 32, 14),
        R("5", 15, 131, 145, 6, 33, 38, 15),
        R("6", 15, 146, 160, 6, 39, 44, 15),
        R("7", 15, 161, 175, 6, 45, 50, 15),
        R("8", 16, 176, 190, 7, 51, 56, 16),
        R("9", 16, 191, 205, 7, 57, 62, 16),
        R("10", 17, 206, 220, 7, 63, 68, 16),
        R("11", 17, 221, 235, 8, 69, 74, 17),
        R("12", 17, 236, 250, 8, 75, 80, 17),
        R("13", 18, 251, 265, 8, 81, 86, 18),
        R("14", 18, 266, 280, 8, 87, 92, 18),
        R("15", 18, 281, 295, 8, 93, 98, 18),
        R("16", 18, 296, 310, 9, 99, 104, 18),
        R("17", 19, 311, 325, 10, 105, 110, 19),
        R("18", 19, 326, 340, 10, 111, 116, 19),
        R("19", 19, 341, 355, 10, 117, 122, 19),
        R("20", 19, 356, 400, 10, 123, 140, 19),
        R("21", 19, 401, 445, 11, 141, 158, 20),
        R("22", 19, 446, 490, 11, 159, 176, 20),
        R("23", 19, 491, 535, 11, 177, 194, 20),
        R("24", 19, 536, 580, 12, 195, 212, 21),
        R("25", 19, 581, 625, 12, 213, 230, 21),
        R("26", 19, 626, 670, 12, 231, 248, 21),
        R("27", 19, 671, 715, 13, 249, 266, 22),
        R("28", 19, 716, 760, 13, 267, 284, 22),
        R("29", 19, 761, 805, 13, 285, 302, 22),
        R("30", 19, 806, 850, 14, 303, 320, 23)
    ];

    public static readonly string[] ChallengeRatings = Recommendations.Select(row => row.ChallengeRating).ToArray();

    public static ChallengeRecommendation RecommendationFor(string rating) =>
        Recommendations.FirstOrDefault(item => item.ChallengeRating == rating) ?? Recommendations[0];

    private static ChallengeRecommendation R(string cr, int ac, int minHp, int maxHp,
        int attack, int minDamage, int maxDamage, int dc)
    {
        var reward = ChallengeRewards.For(cr);
        return new(cr, reward.ProficiencyBonus, ac, minHp, maxHp, attack, minDamage, maxDamage, dc, reward.Experience);
    }

    public static readonly (string Name, string Label)[] DifficultyBands =
    [
        ("Легко", "лёгкая"), ("Средне", "средняя"), ("Сложно", "сложная"), ("Смертельно", "смертельная")
    ];

    // https://www.dndbeyond.com/sources/dnd/basic-rules-2014/building-combat-encounters
    private static readonly Dictionary<int, (int Easy, int Medium, int Hard, int Deadly)> PartyThresholds = new()
    {
        [1] = (25, 50, 75, 100), [2] = (50, 100, 150, 200), [3] = (75, 150, 225, 400),
        [4] = (125, 250, 375, 500), [5] = (250, 500, 750, 1100), [6] = (300, 600, 900, 1400),
        [7] = (350, 750, 1100, 1700), [8] = (450, 900, 1400, 2100), [9] = (550, 1100, 1600, 2400),
        [10] = (600, 1200, 1900, 2800), [11] = (800, 1600, 2400, 3600), [12] = (1000, 2000, 3000, 4500),
        [13] = (1100, 2200, 3400, 5100), [14] = (1250, 2500, 3800, 5700), [15] = (1400, 2800, 4300, 6400),
        [16] = (1600, 3200, 4800, 7200), [17] = (2000, 3900, 5900, 8800), [18] = (2100, 4200, 6300, 9500),
        [19] = (2400, 4900, 7300, 10900), [20] = (2800, 5700, 8500, 12700)
    };

    // Множитель зависит от общего числа монстров в бою, а для малых (<3) и больших (>=6) групп сдвигается на шаг.
    public static double CountMultiplier(int monsterCount, int partySize)
    {
        double[] steps = [0.5, 1, 1.5, 2, 2.5, 3, 4, 5];
        var index = monsterCount switch
        {
            <= 1 => 1,
            2 => 2,
            <= 6 => 3,
            <= 10 => 4,
            <= 14 => 5,
            _ => 6
        };
        if (partySize < 3) index++;
        else if (partySize >= 6) index--;
        return steps[Math.Clamp(index, 0, steps.Length - 1)];
    }

    public static EncounterDifficultyResult CalculateDifficulty(int monsterCount, int baseXp, IReadOnlyList<int> levels)
    {
        // Приложение учитывает всех противников. Исключение малозначимых слабых существ
        // из численности для множителя требует решения мастера.
        var multiplier = CountMultiplier(monsterCount, levels.Count);
        var adjustedXp = (int)Math.Round(baseXp * multiplier, MidpointRounding.AwayFromZero);
        var thresholds = new int[DifficultyBands.Length];
        foreach (var level in levels)
        {
            var row = PartyThresholds[Math.Clamp(level, 1, 20)];
            thresholds[0] += row.Easy;
            thresholds[1] += row.Medium;
            thresholds[2] += row.Hard;
            thresholds[3] += row.Deadly;
        }

        // Порог включён в соответствующую категорию.
        var difficulty = thresholds.Count(threshold => adjustedXp >= threshold);
        var label = difficulty == 0 ? "тривиальная" : DifficultyBands[difficulty - 1].Label;
        return new EncounterDifficultyResult(difficulty, label, baseXp, adjustedXp, multiplier,
            levels.Count, monsterCount, thresholds);
    }
}
