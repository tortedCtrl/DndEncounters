// Adapted for C# from the System Reference Document 5.2.1 (SRD 5.2.1) by Wizards of the Coast LLC.
// Source: https://www.dndbeyond.com/srd
// Creative Commons Attribution 4.0 International License: https://creativecommons.org/licenses/by/4.0/legalcode
namespace DndEncounters;

// Для опасности 0 учитываем оба варианта опыта. По умолчанию сохраняем прежние 10 XP.
internal sealed record ChallengeReward(string ChallengeRating, int ProficiencyBonus, int Experience,
    int? AlternativeExperience = null);

internal static class ChallengeRewards
{
    // Таблицы опыта и бонуса мастерства совпадают в обеих редакциях.
    // https://www.dndbeyond.com/sources/dnd/basic-rules-2014/monsters
    // https://www.dndbeyond.com/sources/dnd/br-2024/how-to-use-a-monster
    private static readonly ChallengeReward[] Rows =
    [
        new("0", 2, 10, 0),
        new("1/8", 2, 25),
        new("1/4", 2, 50),
        new("1/2", 2, 100),
        new("1", 2, 200),
        new("2", 2, 450),
        new("3", 2, 700),
        new("4", 2, 1100),
        new("5", 3, 1800),
        new("6", 3, 2300),
        new("7", 3, 2900),
        new("8", 3, 3900),
        new("9", 4, 5000),
        new("10", 4, 5900),
        new("11", 4, 7200),
        new("12", 4, 8400),
        new("13", 5, 10000),
        new("14", 5, 11500),
        new("15", 5, 13000),
        new("16", 5, 15000),
        new("17", 6, 18000),
        new("18", 6, 20000),
        new("19", 6, 22000),
        new("20", 6, 25000),
        new("21", 7, 33000),
        new("22", 7, 41000),
        new("23", 7, 50000),
        new("24", 7, 62000),
        new("25", 8, 75000),
        new("26", 8, 90000),
        new("27", 8, 105000),
        new("28", 8, 120000),
        new("29", 9, 135000),
        new("30", 9, 155000)
    ];

    public static string[] Ratings() => Rows.Select(row => row.ChallengeRating).ToArray();

    public static ChallengeReward For(string rating) =>
        Rows.FirstOrDefault(row => row.ChallengeRating == rating)
        ?? throw new ArgumentOutOfRangeException(nameof(rating), rating, "Неизвестный показатель опасности.");
}
