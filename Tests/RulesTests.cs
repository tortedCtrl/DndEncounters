namespace DndEncounters.Tests;

public sealed class RulesTests
{
    // При изменении таблиц сверять ожидаемые значения с источниками,
    // указанными в Rules2014, Rules2024 и ChallengeRewards.
    [Theory]
    [InlineData("0", 2, 13, 1, 6, 3, 0, 1, 13, 10)]
    [InlineData("1/8", 2, 13, 7, 35, 3, 2, 3, 13, 25)]
    [InlineData("1/4", 2, 13, 36, 49, 3, 4, 5, 13, 50)]
    [InlineData("1/2", 2, 13, 50, 70, 3, 6, 8, 13, 100)]
    [InlineData("1", 2, 13, 71, 85, 3, 9, 14, 13, 200)]
    [InlineData("2", 2, 13, 86, 100, 3, 15, 20, 13, 450)]
    [InlineData("3", 2, 13, 101, 115, 4, 21, 26, 13, 700)]
    [InlineData("4", 2, 14, 116, 130, 5, 27, 32, 14, 1100)]
    [InlineData("5", 3, 15, 131, 145, 6, 33, 38, 15, 1800)]
    [InlineData("6", 3, 15, 146, 160, 6, 39, 44, 15, 2300)]
    [InlineData("7", 3, 15, 161, 175, 6, 45, 50, 15, 2900)]
    [InlineData("8", 3, 16, 176, 190, 7, 51, 56, 16, 3900)]
    [InlineData("9", 4, 16, 191, 205, 7, 57, 62, 16, 5000)]
    [InlineData("10", 4, 17, 206, 220, 7, 63, 68, 16, 5900)]
    [InlineData("11", 4, 17, 221, 235, 8, 69, 74, 17, 7200)]
    [InlineData("12", 4, 17, 236, 250, 8, 75, 80, 17, 8400)]
    [InlineData("13", 5, 18, 251, 265, 8, 81, 86, 18, 10000)]
    [InlineData("14", 5, 18, 266, 280, 8, 87, 92, 18, 11500)]
    [InlineData("15", 5, 18, 281, 295, 8, 93, 98, 18, 13000)]
    [InlineData("16", 5, 18, 296, 310, 9, 99, 104, 18, 15000)]
    [InlineData("17", 6, 19, 311, 325, 10, 105, 110, 19, 18000)]
    [InlineData("18", 6, 19, 326, 340, 10, 111, 116, 19, 20000)]
    [InlineData("19", 6, 19, 341, 355, 10, 117, 122, 19, 22000)]
    [InlineData("20", 6, 19, 356, 400, 10, 123, 140, 19, 25000)]
    [InlineData("21", 7, 19, 401, 445, 11, 141, 158, 20, 33000)]
    [InlineData("22", 7, 19, 446, 490, 11, 159, 176, 20, 41000)]
    [InlineData("23", 7, 19, 491, 535, 11, 177, 194, 20, 50000)]
    [InlineData("24", 7, 19, 536, 580, 12, 195, 212, 21, 62000)]
    [InlineData("25", 8, 19, 581, 625, 12, 213, 230, 21, 75000)]
    [InlineData("26", 8, 19, 626, 670, 12, 231, 248, 21, 90000)]
    [InlineData("27", 8, 19, 671, 715, 13, 249, 266, 22, 105000)]
    [InlineData("28", 8, 19, 716, 760, 13, 267, 284, 22, 120000)]
    [InlineData("29", 9, 19, 761, 805, 13, 285, 302, 22, 135000)]
    [InlineData("30", 9, 19, 806, 850, 14, 303, 320, 23, 155000)]
    public void MonsterRecommendationsAndSharedRewards(string rating, int proficiency, int armor,
        int minHp, int maxHp, int attack, int minDamage, int maxDamage, int saveDc, int xp)
    {
        var expected = new ChallengeRecommendation(rating, proficiency, armor, minHp, maxHp, attack,
            minDamage, maxDamage, saveDc, xp);
        Assert.Equal(expected, Rules2014.RecommendationFor(rating));
        var reward = Rules2024.RecommendationFor(rating);
        Assert.Equal(rating, reward.ChallengeRating);
        Assert.Equal(proficiency, reward.ProficiencyBonus);
        Assert.Equal(xp, reward.Experience);
        Assert.Equal(rating == "0" ? 0 : (int?)null, reward.AlternativeExperience);
    }

    [Theory]
    [InlineData(1, 25, 50, 75, 100, 50, 75, 100)]
    [InlineData(2, 50, 100, 150, 200, 100, 150, 200)]
    [InlineData(3, 75, 150, 225, 400, 150, 225, 400)]
    [InlineData(4, 125, 250, 375, 500, 250, 375, 500)]
    [InlineData(5, 250, 500, 750, 1100, 500, 750, 1100)]
    [InlineData(6, 300, 600, 900, 1400, 600, 1000, 1400)]
    [InlineData(7, 350, 750, 1100, 1700, 750, 1300, 1700)]
    [InlineData(8, 450, 900, 1400, 2100, 1000, 1700, 2100)]
    [InlineData(9, 550, 1100, 1600, 2400, 1300, 2000, 2600)]
    [InlineData(10, 600, 1200, 1900, 2800, 1600, 2300, 3100)]
    [InlineData(11, 800, 1600, 2400, 3600, 1900, 2900, 4100)]
    [InlineData(12, 1000, 2000, 3000, 4500, 2200, 3700, 4700)]
    [InlineData(13, 1100, 2200, 3400, 5100, 2600, 4200, 5400)]
    [InlineData(14, 1250, 2500, 3800, 5700, 2900, 4900, 6200)]
    [InlineData(15, 1400, 2800, 4300, 6400, 3300, 5400, 7800)]
    [InlineData(16, 1600, 3200, 4800, 7200, 3800, 6100, 9800)]
    [InlineData(17, 2000, 3900, 5900, 8800, 4500, 7200, 11700)]
    [InlineData(18, 2100, 4200, 6300, 9500, 5000, 8700, 14200)]
    [InlineData(19, 2400, 4900, 7300, 10900, 5500, 10700, 17200)]
    [InlineData(20, 2800, 5700, 8500, 12700, 6400, 13200, 22000)]
    public void PartyThresholds2014AndBudgetLimits2024(int level, int easy, int medium, int hard,
        int deadly, int low, int moderate, int high)
    {
        var difficulty = Rules2014.CalculateDifficulty(1, 100, [level]);
        Assert.Equal(new[] { easy, medium, hard, deadly }, difficulty.Thresholds);
        for (var size = 1; size <= 8; size++)
        {
            var budget = Rules2024.CalculateBudget(level, size);
            Assert.Equal(new Rules2024.XpBudget(low * size, moderate * size, high * size), budget);
            Assert.Equal(Rules2024.Difficulty.Low, budget.LowestFittingBudget(budget.Low));
            Assert.Equal(Rules2024.Difficulty.Moderate, budget.LowestFittingBudget(budget.Low + 1));
            Assert.Equal(Rules2024.Difficulty.Moderate, budget.LowestFittingBudget(budget.Moderate));
            Assert.Equal(Rules2024.Difficulty.High, budget.LowestFittingBudget(budget.Moderate + 1));
            Assert.Equal(Rules2024.Difficulty.High, budget.LowestFittingBudget(budget.High));
            Assert.Null(budget.LowestFittingBudget(budget.High + 1));
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(21, 1)]
    [InlineData(3, 0)]
    [InlineData(2, -1)]
    public void InvalidPartyRejectedByBudgetCalculator(int level, int size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Rules2024.CalculateBudget(level, size));

    [Theory]
    [InlineData(1, 1.5, 1, 0.5)]
    [InlineData(2, 2, 1.5, 1)]
    [InlineData(3, 2.5, 2, 1.5)]
    [InlineData(6, 2.5, 2, 1.5)]
    [InlineData(7, 3, 2.5, 2)]
    [InlineData(10, 3, 2.5, 2)]
    [InlineData(11, 4, 3, 2.5)]
    [InlineData(14, 4, 3, 2.5)]
    [InlineData(15, 5, 4, 3)]
    public void PartySizeChangesMultiplier2014(int count, double small, double normal, double large)
    {
        Assert.Equal(small, Rules2014.CountMultiplier(count, 2));
        Assert.Equal(normal, Rules2014.CountMultiplier(count, 3));
        Assert.Equal(normal, Rules2014.CountMultiplier(count, 5));
        Assert.Equal(large, Rules2014.CountMultiplier(count, 6));
    }

    [Fact]
    public void DifficultyUsesAdjustedExperienceButRewardsUseBaseExperience()
    {
        EncounterMember[] enemies =
        [
            new() { ChallengeRating = "1", Count = 2 },
            new() { ChallengeRating = "1/4", Count = 2 }
        ];
        var result = Assert.IsType<EncounterDifficultyResult>(MonsterRules.CalculateDifficulty(enemies, [3, 3, 3, 2]));
        Assert.Equal(4, result.MonsterCount);
        Assert.Equal(500, result.BaseXp);
        Assert.Equal(1000, result.AdjustedXp);
        Assert.Equal(3, result.Level);
        Assert.Equal(125, MonsterRules.ExperiencePerHero(result.BaseXp, result.PartySize));
        Assert.Equal(0, MonsterRules.ExperiencePerHero(result.BaseXp, 0));
        Assert.Null(MonsterRules.CalculateDifficulty(enemies, []));
        Assert.Null(MonsterRules.CalculateDifficulty([], [1]));
    }

    [Theory]
    [InlineData(1, 10, 10)]
    [InlineData(21, 10, 10)]
    [InlineData(22, 11, 11)]
    [InlineData(59, 29, 29)]
    [InlineData(60, 30, 30)]
    [InlineData(61, 30, 30)]
    [InlineData(62, 31, 30)]
    [InlineData(80, 40, 30)]
    [InlineData(int.MaxValue, 1073741823, 30)]
    public void ConcentrationLimitDependsOnEdition(int damage, int dc2014, int dc2024)
    {
        Assert.Equal(dc2014, Rules2014.ConcentrationDifficulty(damage));
        Assert.Equal(dc2024, Rules2024.ConcentrationDifficulty(damage));
    }
}
