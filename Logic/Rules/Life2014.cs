namespace DndEncounters;

internal static class Life2014
{
    internal const string Endurance = "Непоколебимая стойкость";
    internal const string Chaos = "Поток хаоса";
    internal static bool Resilient(CharacterSheet s) => s.Race is { Edition:2014, Name:"Полуорк" or "Орк" };
    internal static bool Dead(CharacterSheet s) => s.Current == 0 && s.Failures >= 3;
    internal static bool Dying(CharacterSheet s) => s.Current == 0 && s.Failures < 3 && s.Successes < 3;
    internal static void Rise(CharacterSheet s)
    {
        s.Current = 1;
        s.Successes = s.Failures = 0;
    }

    internal static void Damage(CharacterSheet s,int previous,int maximum,int taken,bool critical,bool automatic,DamageType? type = null,Func<int>? die = null)
    {
        if (taken <= 0 || s.Current != 0) return;
        if (automatic && previous > 0 && s.Active.RemoveAll(p => p.BookId == 104) > 0)
        {
            Rise(s);
            return;
        }
        if (taken - previous >= maximum)
        {
            s.Failures = 3;
            s.Successes = 0;
        }
        else if (previous == 0)
        {
            if (s.Successes == 3) s.Successes = s.Failures = 0;
            s.Failures = Math.Min(3,s.Failures + (critical ? 2 : 1));
        }
        else if (automatic)
        {
            string? use = Resilient(s) && s.Used.GetValueOrDefault(Endurance) == 0 ? Endurance :
                ClassAbilities2014.Level(s,"Клятва древних") >= 15 && s.Used.GetValueOrDefault("Бессмертный страж") == 0 ?
                "Бессмертный страж" : null;
            if (use != null) { Rise(s); s.Used[use] = 1; return; }
            die ??= () => Random.Shared.Next(1,21);
            if (ClassAbilities2014.Level(s,"Теневая магия") >= 1 && type != DamageType.Radiant && !critical &&
                s.Used.GetValueOrDefault("Сила могилы") == 0 &&
                die() + new HeroStats(s).Saving("Харизма") >= 5L + taken)
            {
                Rise(s);
                s.Used["Сила могилы"] = 1;
            }
            else if (ClassAbilities2014.Level(s,"Варвар") >= 11 && s.Get("Активно/Ярость") == "1")
            {
                int dc = 10 + 5*s.Number("Проверки непреклонной ярости");
                s.Fields["Проверки непреклонной ярости"] = (s.Number("Проверки непреклонной ярости")+1).ToString();
                if (die()+new HeroStats(s).Saving("Телосложение") >= dc) Rise(s);
            }
        }
    }

    internal static void AdjustSave(CharacterSheet s,bool success,int delta,bool rise)
    {
        if (s.Current != 0 || delta is not (-1 or 1) || delta > 0 && !Dying(s)) return;
        if (success) s.Successes = Math.Clamp(s.Successes+delta,0,3);
        else s.Failures = Math.Clamp(s.Failures+delta,0,3);
        if (s.Successes == 3 && success && delta > 0 && rise) Rise(s);
    }

    internal static string Save(CharacterSheet s,int roll,bool rise,int bonus = 0)
    {
        if (!Dying(s) || roll is < 1 or > 20) throw new ArgumentException("Спасбросок от смерти сейчас недоступен.");
        if (roll == 20) { Rise(s); return "20 · герой приходит в себя с 1 хитом"; }
        bool success = roll != 1 && roll + bonus >= 10;
        if (success) s.Successes++;
        else s.Failures = Math.Min(3,s.Failures + (roll == 1 ? 2 : 1));
        if (success && ClassAbilities2014.Level(s,"Бессмертный") >= 6 && s.Used.GetValueOrDefault("Отринув смерть") == 0)
        {
            s.Used["Отринув смерть"] = 1;
            var stats = new HeroStats(s);
            stats.ChangeHealth(Math.Max(1,Random.Shared.Next(1,9)+stats.Mod("Телосложение")),false);
            return $"Отринув смерть · восстановлено {s.Current} хитов";
        }
        if (s.Successes == 3 && rise) { Rise(s); return $"{roll} · три успеха, герой получает 1 хит"; }
        return $"{roll} · " + (Dead(s) ? "три провала" : s.Successes == 3 ? "состояние стабильно" :
            success ? $"успех {s.Successes}/3" : $"провалы {s.Failures}/3");
    }

    internal static IEnumerable<ResourcePool> Rerolls(CharacterSheet s, bool saving,bool attack = false)
    {
        foreach (var p in HeroRules2014.Pools(s,new HeroStats(s)))
            if ((p.Name is "Везунчик" or Chaos or "Хроно-сдвиг" || saving && p.Name == "Упорный" ||
                saving && p.Name == "Ци" && ClassAbilities2014.Level(s,"Монах") >= 14 ||
                (saving || attack) && p.Name == "Любимчик богов" ||
                !attack && p.Name == "Удача темнейшего" ||
                !saving && !attack && p.Name == SpellRules2014.Points && ClassAbilities2014.Level(s,"Чародей") >= 5)
                && s.Used.GetValueOrDefault(p.Name) < p.Max)
                yield return p;
    }
}
