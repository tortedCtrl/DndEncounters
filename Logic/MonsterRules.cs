namespace DndEncounters;

public static class MonsterRules
{
    public static string[] ChallengeRatings => GameRules.ChallengeRatings;

    public static readonly string[] AbilityNames =
        ["Сила", "Ловкость", "Телосложение", "Интеллект", "Мудрость", "Харизма"];

    public static ChallengeRecommendation RecommendationFor(string rating) => GameRules.RecommendationFor(rating);

    public static int AbilityModifier(int score) => (int)Math.Floor((score - 10) / 2d);

    public static int InitiativeBonus(int dexterity, int? customBonus = null) =>
        customBonus ?? AbilityModifier(dexterity);

    public static int RecommendedPassivePerception(int wisdom, bool proficient, int proficiencyBonus) =>
        10 + AbilityModifier(wisdom) + (proficient ? proficiencyBonus : 0);

    private static double AveragePerDie(string hitDie, int constitution) =>
        (CombatRules.ParseDieSides(hitDie) + 1) / 2d + AbilityModifier(constitution);

    // Сохраняем прежние различия: подсказка учитывает отдельный модификатор хитов,
    // а при сохранении пустого поля число костей рассчитывается по полному значению хитов.
    public static int SuggestedHitDice(int hp, string hitDie, int constitution, int hpModifier) =>
        Math.Max(1, (int)Math.Ceiling(Math.Max(1, hp - hpModifier) / Math.Max(0.1d, AveragePerDie(hitDie, constitution))));

    public static int DefaultHitDice(int hp, string hitDie, int constitution) =>
        Math.Max(1, (int)Math.Ceiling(hp / Math.Max(1d, AveragePerDie(hitDie, constitution))));

    public static int ExperienceFor(string? rating) => RecommendationFor(rating ?? "0").Experience;

    public static int MonsterExperience(EncounterMember member) =>
        ExperienceFor(member.ChallengeRating) * Math.Max(1, member.Count);

    public static int MonsterExperience(IEnumerable<EncounterMember> monsters) =>
        monsters.Sum(MonsterExperience);

    public static int PartySize(IEnumerable<EncounterMember> heroes) =>
        heroes.Sum(member => Math.Max(1, member.Count));

    // Опыт делится поровну между героями, остаток отбрасывается.
    public static int ExperiencePerHero(int totalExperience, int partySize) =>
        partySize <= 0 ? 0 : totalExperience / partySize;

    public static EncounterDifficultyResult? CalculateDifficulty(
        IEnumerable<EncounterMember> monsters, IEnumerable<int> partyLevels)
    {
        var members = monsters.ToList();
        var levels = partyLevels.ToList();
        if (members.Count == 0 || levels.Count == 0)
            return null;

        var count = members.Sum(member => Math.Max(1, member.Count));
        return GameRules.CalculateDifficulty(count, MonsterExperience(members), levels);
    }

    public static readonly Dictionary<string, string> SavingThrowAbilities =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Сил"] = "Сила",
            ["Сила"] = "Сила",
            ["Лов"] = "Ловкость",
            ["Ловкость"] = "Ловкость",
            ["Тел"] = "Телосложение",
            ["Телосложение"] = "Телосложение",
            ["Инт"] = "Интеллект",
            ["Интеллект"] = "Интеллект",
            ["Муд"] = "Мудрость",
            ["Мудрость"] = "Мудрость",
            ["Хар"] = "Харизма",
            ["Харизма"] = "Харизма"
        };

    public static readonly Dictionary<string, string> SkillAbilities =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Атлетика"] = "Сила",
            ["Акробатика"] = "Ловкость",
            ["Ловкость рук"] = "Ловкость",
            ["Скрытность"] = "Ловкость",
            ["Магия"] = "Интеллект",
            ["История"] = "Интеллект",
            ["Природа"] = "Интеллект",
            ["Религия"] = "Интеллект",
            ["Анализ"] = "Интеллект",
            ["Восприятие"] = "Мудрость",
            ["Выживание"] = "Мудрость",
            ["Медицина"] = "Мудрость",
            ["Проницательность"] = "Мудрость",
            ["Уход за животными"] = "Мудрость",
            ["Запугивание"] = "Харизма",
            ["Выступление"] = "Харизма",
            ["Обман"] = "Харизма",
            ["Убеждение"] = "Харизма"
        };

    public static int GetSaveModifier(
        string abilityName,
        IReadOnlyDictionary<string, int> abilities,
        int proficiencyBonus)
    {
        var ability = SavingThrowAbilities[abilityName];
        var score = abilities[ability];

        return AbilityModifier(score) + proficiencyBonus;
    }

    public static int GetSkillModifier(
        string skillName,
        IReadOnlyDictionary<string, int> abilities,
        int proficiencyBonus)
    {
        var ability = SkillAbilities[skillName];
        var score = abilities[ability];

        return AbilityModifier(score) + proficiencyBonus;
    }
}
