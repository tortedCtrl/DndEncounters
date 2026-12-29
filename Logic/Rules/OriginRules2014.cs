namespace DndEncounters;

public sealed class OriginRules2014
{
    public string Name { get; init; } = "";
    public Dictionary<string, int> Bonuses { get; init; } = [];
    public int[] Choices { get; init; } = [];
    public bool Flexible { get; init; }
    public bool SaveChoice { get; init; }
    public string[] Skills { get; init; } = [];
    public int SkillCount { get; init; }
    public string[] SkillOptions { get; init; } = [];
    public bool Expertise { get; init; }
    public int? Vision { get; init; }
    public int? Speed { get; init; }
    public int ExtraSpeed { get; init; }
    public int Initiative { get; init; }
    public bool InitiativeMastery { get; init; }
    public int Passive { get; init; }
    public int HpPerLevel { get; init; }
    public int Armor { get; init; }
    public string[] Resistances { get; init; } = [];
    public string[] Immunities { get; init; } = [];
    public Dictionary<string, int> Movement { get; init; } = [];
    public bool LightArmorFlight { get; init; }
    public bool ConcentrationAdvantage { get; init; }
    public bool DualWielder { get; init; }
    public bool HeavyAttack { get; init; }
    public bool RangedAttack { get; init; }
    public bool MediumArmorMaster { get; init; }
    public bool FixedArmor { get; init; }
    public bool AllowWornArmor { get; init; }
    public string? ArmorAbility { get; init; }
    public int NaturalArmor { get; init; }

    public sealed record Spell(string Name, int Level, bool Unlimited);
    public Spell[] Spells { get; init; } = [];
    public string[] ResistanceChoices { get; init; } = [];

    internal static IEnumerable<(CharacterOrigin Item, OriginRules2014 Rule)> Active(CharacterSheet sheet)
    {
        if (sheet.Race != null && Selected(sheet) is { } race) yield return (sheet.Race, race);
        if (sheet.Background?.Rules is { } background) yield return (sheet.Background, background);
        foreach (var feat in sheet.Feats)
            if (feat.Rules != null) yield return (feat, feat.Rules);
    }

    internal static IEnumerable<(string Key, Spell Spell, bool ShortRest)> Magic(CharacterSheet sheet) =>
        Active(sheet).SelectMany(pair => pair.Rule.Spells.Where(spell => spell.Level <= sheet.Level)
            .Select(spell => ($"{pair.Item.Name} · {spell.Name}", spell, pair.Rule.ShortRest)));

    public int? MediumAtLevel { get; init; }
    public int Uses { get; init; }
    public bool UsesMastery { get; init; }
    public bool ShortRest { get; init; }
    public string? Resource { get; init; }
    public string[] Requires13 { get; init; } = [];
    public string[] RequiresRace { get; init; } = [];
    public string? RequiresSubrace { get; init; }
    public string? RequiresFeat { get; init; }
    public string? RequiresBackground { get; init; }

    internal bool Valid() => Bonuses != null && Choices != null && Skills != null && SkillOptions != null &&
        Resistances != null && Immunities != null && Movement != null && Spells != null && Spells.All(x => x != null) &&
        ResistanceChoices != null && Requires13 != null && RequiresRace != null && SkillCount is >= 0 and <= 18;

    internal bool Meets(CharacterSheet s, HeroStats stats)
    {
        if (Requires13.Length > 0 && !Requires13.Any(a => stats.Abilities.GetValueOrDefault(a) >= 13)) return false;
        if (RequiresFeat != null && !s.Feats.Any(f => f.Name == RequiresFeat)) return false;
        if (RequiresBackground != null && (s.Background?.Name ?? s.Get("Предыстория")) != RequiresBackground) return false;
        if (RequiresSubrace != null && s.Get("Подраса") != RequiresSubrace) return false;
        return RequiresRace.Length == 0 || RequiresRace.Contains(s.Race?.Name ?? s.Get("Раса"), StringComparer.OrdinalIgnoreCase);
    }

    internal static OriginRules2014? Selected(CharacterSheet s) =>
        s.Race?.Subraces.FirstOrDefault(x => x.Name == s.Get("Подраса")) ?? s.Race?.Rules;

    internal enum OptionKind { Ability, Scheme, Skill, Expertise, Resistance }
    internal record Option(string Key, string Label, string[] Values, OptionKind Kind, int Bonus = 0);
    internal IEnumerable<Option> Options(CharacterSheet s, CharacterOrigin item)
    {
        string prefix = $"{item.Id}/{Name}/";
        if (ResistanceChoices.Length > 0)
            yield return new(prefix + "resistance", "Сопротивление урону", ResistanceChoices, OptionKind.Resistance);
        var amounts = Choices;
        if (Flexible)
        {
            yield return new(prefix + "scheme", "Повышения", ["+2 и +1", "+1, +1 и +1"], OptionKind.Scheme);
            if (s.Get(prefix + "scheme") == "+1, +1 и +1") amounts = [1, 1, 1];
        }
        var available = (item is HomebrewFeat ? item.Abilities.Split(',', StringSplitOptions.TrimEntries)
            : MonsterRules.AbilityNames).Except(Bonuses.Keys).ToList();
        for (int i = 0; i < amounts.Length; i++)
        {
            string key = prefix + "ability" + i;
            yield return new(key, $"Характеристика +{amounts[i]}", available.ToArray(), OptionKind.Ability, amounts[i]);
            available.Remove(s.Get(key));
        }
        var skills = (SkillOptions.Length > 0 ? SkillOptions : MonsterRules.SkillAbilities.Keys.ToArray()).ToList();
        for (int i = 0; i < SkillCount; i++)
        {
            string key = prefix + "skill" + i;
            yield return new(key, "Навык", skills.ToArray(), OptionKind.Skill);
            skills.Remove(s.Get(key));
        }
        if (Expertise) yield return new(prefix + "expert", "Компетентность", MonsterRules.SkillAbilities.Keys.ToArray(), OptionKind.Expertise);
    }
}
