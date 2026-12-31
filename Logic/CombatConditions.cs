namespace DndEncounters;

// Отсутствие условия означает ручное снятие. Счётчик измеряется ходами самой цели.
public sealed record ConditionEnd(string Ability = "", int Difficulty = 0, int Turns = 0)
{
    internal bool Valid => Turns > 0 ? Ability == "" && Difficulty == 0 :
        Turns == 0 && Difficulty > 0 && MonsterRules.AbilityNames.Contains(Ability);
    internal string Label => Turns > 0 ? $"Осталось ходов до снятия · {Turns}" :
        $"В начале хода · спасбросок {Ability}, СЛ {Difficulty}";
}

internal sealed record ConditionAction(string Name,bool Remove,ConditionEnd? End)
{
    internal string Text => (Remove ? "Снять" : "Наложить") + " · " + Name +
        (End == null ? "" : End.Turns > 0 ? $" · ходов {End.Turns}" : $" · {End.Ability} СЛ {End.Difficulty}");

    internal static ConditionAction? Parse(string text)
    {
        var parts = text.Split(" · ");
        if (parts.Length is < 2 or > 3 || parts[0] is not ("Снять" or "Наложить") ||
            !CreatureChoices.Conditions.Contains(parts[1])) return null;
        if (parts.Length == 2) return new(parts[1],parts[0] == "Снять",null);
        if (parts[0] == "Снять") return null;
        var tokens = parts[2].Split(' ');
        if (!int.TryParse(tokens[^1],out var n) || n < 1) return null;
        if (tokens is ["ходов",_]) return new(parts[1],false,new(Turns:n));
        if (tokens is [var ability,"СЛ",_] && MonsterRules.AbilityNames.Contains(ability))
            return new(parts[1],false,new(ability,n));
        return null;
    }
}

internal static class CombatConditions
{
    internal static HashSet<string> Names(EncounterMember m) => m.BattleHero?.Sheet?.Conditions ?? m.Conditions;
    internal static Dictionary<string,ConditionEnd> Ends(EncounterMember m) =>
        m.BattleHero?.Sheet?.ConditionEnds ?? m.ConditionEnds;

    private static string Canonical(string name) => name.Trim().ToLowerInvariant() switch
    {
        "опутанность" => "опутан",
        "сбивание с ног" => "сбит с ног",
        "бессознательность" => "без сознания",
        var other => other
    };

    internal static bool Immune(EncounterMember m,string name)
    {
        if (m.BattleHero?.Sheet is {} sheet)
            return new HeroStats(sheet).Effects.Any(e => e.Parameter == SelfParameter.ConditionImmunity &&
                e.Conditions.Contains(name));
        return m.Snapshot?.Monster?.ConditionImmunities?.Split([',',';','\n'],StringSplitOptions.RemoveEmptyEntries)
            .Any(s => Canonical(s) == Canonical(name)) == true;
    }

    internal static void Change(HashSet<string> names,Dictionary<string,ConditionEnd> ends,
        string name,bool remove,ConditionEnd? end)
    {
        if (remove) names.Remove(name); else names.Add(name);
        if (!remove && end is { Valid:true }) ends[name] = end;
        else ends.Remove(name);
    }

    internal static string Apply(EncounterMember m,string name,bool remove,ConditionEnd? end = null)
    {
        if (!remove && Immune(m,name)) return $"{m.Name} · {name} · иммунитет";
        Change(Names(m),Ends(m),name,remove,end);
        if (m.BattleHero?.Sheet is {} s) s.Revision = Guid.NewGuid();
        return $"{m.Name} · {name} · {(remove ? "снято" : "наложено")}";
    }

    internal static bool IsCondition(SelfEffect e) => e.Parameter is SelfParameter.GainCondition or SelfParameter.RemoveCondition;

    internal static IEnumerable<string> ApplyEffects(EncounterMember member,IEnumerable<SelfEffect> effects)
    {
        foreach (var e in effects.Where(IsCondition))
            foreach (var name in e.Conditions)
                yield return Apply(member,name,e.Parameter == SelfParameter.RemoveCondition,e.ConditionEnds?.GetValueOrDefault(name));
    }

    internal static List<string> StartTurn(EncounterMember m,SheetAutomation settings,Func<int>? die = null)
    {
        var report = new List<string>();
        var names = Names(m);
        var ends = Ends(m);
        var automatic = m.MonsterId == null ? settings.HeroConditionSaves : settings.MonsterConditionSaves;
        die ??= () => Random.Shared.Next(1,21);
        var impaired = names.Overlaps(["Паралич","Окаменение","Ошеломление","Без сознания"]);
        bool restrained = names.Contains("Опутан");
        foreach (var (name,end) in ends.ToArray())
        {
            if (!names.Contains(name)) { ends.Remove(name); continue; }
            if (end.Turns > 0)
            {
                if (end.Turns == 1) report.Add(Apply(m,name,true));
                else ends[name] = end with { Turns = end.Turns - 1 };
                continue;
            }
            if (!automatic || !end.Valid) continue;
            if (impaired && end.Ability is "Сила" or "Ловкость")
            {
                report.Add($"{name} · {end.Ability} · автоматический провал");
                continue;
            }
            int bonus;
            bool advantage = false;
            if (m.BattleHero?.Sheet is {} sheet)
            {
                var stats = new HeroStats(sheet);
                bonus = stats.Saving(end.Ability);
                advantage = stats.AdvantageOnSave(end.Ability,true);
            }
            else if (m.Snapshot?.Monster is {} monster)
            {
                bonus = MonsterRules.AbilityModifier(monster.Abilities.GetValueOrDefault(end.Ability,10));
                if (monster.SavingThrows.Any(a => MonsterRules.SavingThrowAbilities.GetValueOrDefault(a) == end.Ability)) bonus += monster.ProficiencyBonus;
            }
            else if (!m.SaveBonuses.TryGetValue(end.Ability,out bonus))
            {
                report.Add($"{name} · {end.Label} · укажите бонус в настройках состояния или проверьте вручную");
                continue;
            }
            int roll = die();
            bool disadvantage = restrained && end.Ability == "Ловкость";
            if (advantage != disadvantage) roll = advantage ? Math.Max(roll,die()) : Math.Min(roll,die());
            long total = (long)roll + bonus;
            bool success = total >= end.Difficulty;
            if (success) Apply(m,name,true);
            report.Add($"{name} · {end.Ability} · {roll} {bonus:+0;-0;+0} = {total} против СЛ {end.Difficulty} · {(success ? "снято" : "остаётся")}");
        }
        return report;
    }
}
