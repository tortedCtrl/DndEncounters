using System.Text.RegularExpressions;

namespace DndEncounters;

internal static class ClassActions2014
{
    internal static string? PoolName(string name) =>
        name.StartsWith("Божественный канал",StringComparison.OrdinalIgnoreCase) ? "Божественный канал" :
        name.StartsWith("Вдохновение барда") ? "Вдохновение барда" :
        name switch
        {
            "Источник магии" => SpellRules2014.Points,
            "Магия договора" or "Использование заклинаний" => null,
            _ => ClassAbilities2014.Label(name)
        };

    internal static bool Toggle(string name) => name is "Песнь клинка" or "Ярость" or "Ужасающий облик";

    internal static IEnumerable<(int Count,int Sides)> Dice(string description)
    {
        foreach (Match match in Regex.Matches(description,@"(?<![а-яa-z0-9])(\d{0,3})[кd](4|6|8|10|12|20|100)\b",RegexOptions.IgnoreCase))
        {
            int amount = match.Groups[1].Length > 0 ? int.Parse(match.Groups[1].Value) : 1;
            if (amount > 0) yield return (amount,int.Parse(match.Groups[2].Value));
        }
    }

    internal static string Use(CharacterSheet s,ResourcePool pool,SheetAutomation auto,int cost=1)
    {
        string key = pool.Name;
        var stats = new HeroStats(s);
        int Level(string name) => ClassAbilities2014.Level(s,name);
        int spent = s.Used.GetValueOrDefault(key);
        if (Toggle(key) && s.Get("Активно/"+key) == "1")
        {
            s.Fields.Remove("Активно/"+key);
            return key + " · завершено";
        }
        if (cost < 1 || auto.FeatUses && cost > pool.Max-spent) throw new ArgumentException("Недостаточно применений.");
        string report = key;
        void Heal(int amount)
        {
            if (auto.Effects) stats.ChangeHealth(amount,false);
            report += $" · лечение {amount}";
        }
        void Temporary(int amount)
        {
            if (auto.Effects) s.Temporary = Math.Max(s.Temporary,amount);
            report += $" · временные хиты {amount}";
        }
        switch (key)
        {
            case "Боевое превосходство":
            case Progression2014.Technique:
                int sides = key == Progression2014.Technique ? 6 : Level("Мастер боевых искусств") switch { >=18 => 12, >=10 => 10, _ => 8 };
                report += $" · к{sides} = {Random.Shared.Next(1,sides+1)}";
                break;
            case "Наложение рук": Heal(cost); break;
            case "Второе дыхание": Heal(Random.Shared.Next(1,11)+Level("Воин")); break;
            case "Исцеление тела": Heal(3*Level("Монах")); break;
            case "Нерушимая жизнь": Heal(Random.Shared.Next(1,9)+Level("Колдун")); break;
            case "Неземное восстановление":
                if (s.Current >= (stats.Maximum+1)/2) throw new ArgumentException("Нужно меньше половины хитов.");
                Heal(stats.Maximum/2); break;
            case "Боевой дух": Temporary(Level("Самурай") >= 15 ? 15 : Level("Самурай") >= 10 ? 10 : 5); break;
            case "Ужасающий облик": Temporary(Random.Shared.Next(1,11)+Level("Колдун")); break;
            case "Лечащий свет":
                if (cost > Math.Max(1,stats.Mod("Харизма"))) throw new ArgumentException("За раз доступно костей до модификатора ХАР, минимум одна.");
                Heal(Enumerable.Range(0,cost).Sum(_ => Random.Shared.Next(1,7))); break;
            case "Утешение летнего двора":
                if (cost > Level("Друид")/2) throw new ArgumentException("За раз можно потратить до половины уровня друида.");
                Heal(Enumerable.Range(0,cost).Sum(_ => Random.Shared.Next(1,7))); Temporary(cost); break;
            case "Песнь клинка":
                if (s.Gear.Any(g => g.Worn && Loadout2014.Category(g) is "Щит" or "Средний доспех" or "Тяжёлый доспех" ||
                    g.Held && Loadout2014.Both(s,g)))
                    throw new ArgumentException("Для песни клинка снимите щит, средний или тяжёлый доспех и освободите вторую руку.");
                break;
            case "Мистический мастер":
                if (auto.Effects) Array.Clear(s.UsedPact);
                report += " · восстановление ячеек договора за минуту"; break;
            case "Вдохновение барда":
                int die = Level("Бард") switch { >=15 => 12, >=10 => 10, >=5 => 8, _ => 6 };
                report += $" · передайте союзнику к{die}"; break;
        }
        if (Toggle(key) && auto.Effects) s.Fields["Активно/"+key] = "1";
        if (auto.FeatUses) s.Used[key] = spent + cost;
        return report + (auto.FeatUses ? $" · осталось {Math.Max(0,pool.Max-spent-cost)}" : " · расход вручную");
    }

    internal static int LifeLimit(CharacterSheet target)
    {
        if (Life2014.Dead(target) || target.Race?.CreatureType.ToLowerInvariant() is "нежить" or "конструкт") return 0;
        int maximum = new HeroStats(target).Maximum;
        return Math.Max(0,maximum/2-(target.Current ?? maximum));
    }

    internal static void PreserveLife(CharacterSheet caster,Dictionary<CharacterSheet,int> targets,SheetAutomation auto)
    {
        int level = ClassAbilities2014.Level(caster,"Домен жизни");
        long total = targets.Values.Sum(n => (long)n);
        if (level < 2 || total < 1 || total > level*5 || targets.Any(t => t.Value <= 0 || t.Value > LifeLimit(t.Key)))
            throw new ArgumentException("Проверьте распределение хитов. Каждую цель можно вылечить только до половины её максимума.");
        var pool = HeroRules2014.Pools(caster,new(caster)).Single(p => p.Name == "Божественный канал");
        Use(caster,pool,auto);
        if (!auto.Effects) return;
        foreach (var (target,amount) in targets) new HeroStats(target).ChangeHealth(amount,false);
    }

    internal static int Smite(CharacterSheet s,int rank,bool pact,bool undead,bool critical,SheetAutomation auto)
    {
        var used = pact ? s.UsedPact : s.UsedSlots;
        if (ClassAbilities2014.Level(s,"Паладин") < 2 || rank is < 1 or > 9 ||
            HeroRules2014.Slots(s,pact)[rank-1] <= (auto.SpellSlots ? used[rank-1] : 0))
            throw new ArgumentException("Нет подходящей ячейки.");
        if (auto.SpellSlots) used[rank-1]++;
        int count = (Math.Min(5,1+rank)+(undead ? 1 : 0)) * (critical ? 2 : 1);
        return Enumerable.Range(0,count).Sum(_ => Random.Shared.Next(1,9));
    }
}
