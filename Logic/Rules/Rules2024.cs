// Adapted for C# from the System Reference Document 5.2.1 (SRD 5.2.1) by Wizards of the Coast LLC.
// Source: https://www.dndbeyond.com/srd
// Creative Commons Attribution 4.0 International License: https://creativecommons.org/licenses/by/4.0/legalcode
namespace DndEncounters;

/// <summary>Справочные данные D&D 2024. В приложении пока выбрана редакция 2014.</summary>
internal static class Rules2024
{
    // SRD 5.2.1, стр. 256. От опасности зависят опыт и бонус мастерства.
    // КД, хиты, атаки, урон и СЛ способностей берутся из карточки конкретного монстра.
    // В открытых правилах 2024 нет таблицы этих ориентиров, аналогичной стр. 274 DMG 2014.
    public const string MonsterSource = "SRD 5.2.1, стр. 256";
    public static readonly string[] ChallengeRatings = ChallengeRewards.Ratings();
    public static ChallengeReward RecommendationFor(string rating) => ChallengeRewards.For(rating);

    // https://www.dndbeyond.com/sources/dnd/br-2024/rules-glossary
    public const string ConcentrationDescription =
        "СЛ равна половине полученного урона с округлением вниз, минимум 10 и максимум 30.";

    public static int ConcentrationDifficulty(int damage) => Math.Clamp(damage / 2, 10, 30);

    // https://www.dndbeyond.com/sources/dnd/br-2024/dms-toolbox
    public const string DifficultyDescription =
        "Бюджет опыта зависит от уровня и размера группы. Опыт монстров суммируется без множителя численности.";

    public enum Difficulty { Low, Moderate, High }

    public readonly record struct XpBudget(int Low, int Moderate, int High)
    {
        // Справочное сравнение с лимитами, а не официальная оценка исхода боя.
        // null означает, что даже высокого бюджета недостаточно.
        public Difficulty? LowestFittingBudget(int totalXp)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(totalXp);
            if (totalXp <= Low) return Difficulty.Low;
            if (totalXp <= Moderate) return Difficulty.Moderate;
            if (totalXp <= High) return Difficulty.High;
            return null;
        }
    }

    // SRD 5.2.1, стр. 202. Бюджет на одного персонажа для низкой, средней и высокой сложности.
    private static readonly Dictionary<int, XpBudget> PerCharacter = new()
    {
        [1] = new(50, 75, 100),
        [2] = new(100, 150, 200),
        [3] = new(150, 225, 400),
        [4] = new(250, 375, 500),
        [5] = new(500, 750, 1100),
        [6] = new(600, 1000, 1400),
        [7] = new(750, 1300, 1700),
        [8] = new(1000, 1700, 2100),
        [9] = new(1300, 2000, 2600),
        [10] = new(1600, 2300, 3100),
        [11] = new(1900, 2900, 4100),
        [12] = new(2200, 3700, 4700),
        [13] = new(2600, 4200, 5400),
        [14] = new(2900, 4900, 6200),
        [15] = new(3300, 5400, 7800),
        [16] = new(3800, 6100, 9800),
        [17] = new(4500, 7200, 11700),
        [18] = new(5000, 8700, 14200),
        [19] = new(5500, 10700, 17200),
        [20] = new(6400, 13200, 22000)
    };

    // Правила используют один уровень группы. Не выбираем способ усреднения разных уровней за мастера.
    public static XpBudget CalculateBudget(int partyLevel, int partySize)
    {
        if (!PerCharacter.TryGetValue(partyLevel, out var budget))
            throw new ArgumentOutOfRangeException(nameof(partyLevel), partyLevel, "Уровень группы должен быть от 1 до 20.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(partySize);
        checked
        {
            return new XpBudget(budget.Low * partySize, budget.Moderate * partySize, budget.High * partySize);
        }
    }
}
