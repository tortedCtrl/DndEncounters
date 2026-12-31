namespace DndEncounters;

// Basic Rules 2014, chapters 1, 3, 6, 8. Pact Magic is a separate slot pool.
internal static class HeroRules2014
{
    internal static readonly int[] Standard = [15, 14, 13, 12, 10, 8];
    private static readonly int[] Costs = [0, 1, 2, 3, 4, 5, 7, 9];
    internal static int Cost(int[] scores) => scores.Sum(n => n is >= 8 and <= 15 ? Costs[n - 8] : 100);
    internal static int RollScore() => RollScore(out _);
    private static int RollScore(out int[] dice)
    {
        dice = Enumerable.Range(0, 4).Select(_ => Random.Shared.Next(1, 7)).ToArray();
        return dice.Sum() - dice.Min();
    }

    internal static void RollAbilities(CharacterSheet s)
    {
        s.ScoreDice = new int[6][];
        for (int i=0;i<6;i++) s.Scores[i] = RollScore(out s.ScoreDice[i]);
    }

    internal static void SetBase(CharacterSheet s,int index,int value)
    {
        if (s.Method is ScoreMethod.Standard or ScoreMethod.Roll)
        {
            int other = Array.IndexOf(s.Scores,value);
            if (other < 0) throw new ArgumentException("Выберите одно из доступных значений.");
            s.Scores[other] = s.Scores[index];
            if (s.ScoreDice is { Length:6 } dice) (dice[other],dice[index]) = (dice[index],dice[other]);
        }
        s.Scores[index] = value;
    }

    internal static bool Meets(HeroClass c, IReadOnlyDictionary<string, int> scores)
    {
        if (c.Custom != null) return c.Approved;
        bool Has(string ability) => scores[ability] >= 13;
        return c.Name switch
        {
            "Воин" => Has("Сила") || Has("Ловкость"),
            "Варвар" => Has("Сила"),
            "Паладин" => Has("Сила") && Has("Харизма"),
            "Следопыт" or "Монах" => Has("Ловкость") && Has("Мудрость"),
            "Плут" => Has("Ловкость"),
            "Друид" or "Жрец" => Has("Мудрость"),
            "Изобретатель" or "Волшебник" => Has("Интеллект"),
            "Бард" or "Чародей" or "Колдун" => Has("Харизма"),
            _ => false
        };
    }

    internal static bool CanAdd(CharacterSheet s, HeroClass next, HeroStats stats) =>
        s.Level < 20 && !s.Classes.Any(c => c.Name == next.Name) &&
        (s.Classes.Count == 0 || s.Classes.Append(next).All(c => Meets(c, stats.Abilities)));

    internal static void Advance(CharacterSheet s, HeroClass c)
    {
        if (s.Level >= 20 || !s.Classes.Contains(c) && !CanAdd(s, c, new HeroStats(s)))
            throw new InvalidOperationException("Проверьте уровень и требования мультикласса.");
        var oldPact = c.Magic == ClassMagic.Pact && c.Level > 0 ? Slots(s, true) : null;
        c.Dice.Add(s.Level == 0 ? c.Die : c.Die / 2 + 1);
        if (!s.Classes.Contains(c)) s.Classes.Add(c);
        if (oldPact != null)
        {
            var slots = Slots(s, true);
            int rank = Array.FindIndex(slots, n => n > 0);
            if (rank >= 0 && slots.Count(n => n > 0) == 1 && oldPact[rank] == 0)
            {
                int spent = Math.Min(slots[rank], s.UsedPact.Sum());
                Array.Clear(s.UsedPact);
                s.UsedPact[rank] = spent;
            }
        }
    }

    internal static void Wear(CharacterSheet s, Gear gear)
    {
        if (Loadout2014.Equipped(gear)) Loadout2014.Remove(gear);
        else Loadout2014.Equip(s,gear);
    }

    internal static bool CanAttune(CharacterSheet s, Gear g) =>
        g.Item.RequiresAttunement && (g.Attuned || MagicItems2014.MayAttune(s,g.Item) && Equipment2014.CanUse(s, g.Item) && s.Gear.Count(x => x.Attuned) < (ClassAbilities2014.Level(s,"Изобретатель") switch
        { >= 18 => 6, >= 14 => 5, >= 10 => 4, _ => 3 }));

    internal static void UseItemSpell(CharacterSheet s, Gear gear, ChargedSpell entry, SheetAutomation? options = null)
    {
        options ??= new();
        var item = gear.Item;
        if (!Equipment2014.CanUse(s, item) || !s.Gear.Contains(gear) || !MagicItems2014.CanCast(gear) || !item.Spells.Contains(entry) || item.RequiresAttunement && !gear.Attuned ||
            !MagicItems2014.Ready(s,gear,entry,options.ItemCharges) ||
            MagicItems2014.Spell(gear,entry) is not { } spell)
            throw new ArgumentException("Проверьте настройку, заряды и наличие заклинания.");
        if (options.Effects) SpellBook2014.Apply(s, spell, spell.ForCaster(s,entry.Rank ?? spell.Level,fixedDc:gear.Magic?.ItemDc),entry.NoConcentration);
        if (options.ItemCharges && entry.OncePerDawn) gear.SpentItemSpells.Add(entry.Spell.Id);
        if (options.ItemCharges && entry.Cost > 0) ArtifactRules.Spend(gear,entry.Cost);
    }

    internal static int[] Slots(CharacterSheet s, bool pact)
    {
        var result = BaseSlots(s, pact);
        if (!pact)
            for (int i = 0; i < result.Length; i++) result[i] += s.CreatedSlots[i];
        return result;
    }

    private static int[] BaseSlots(CharacterSheet s, bool pact)
    {
        var casters = s.Classes.Where(c => (c.Magic == ClassMagic.Pact) == pact && c.Slots().Any(n => n > 0)).ToList();
        if (casters.Count == 0) return new int[9];
        if (casters.Count == 1) return casters[0].Slots();
        if (pact) return Enumerable.Range(0, 9).Select(i => casters.Sum(c => c.Slots()[i])).ToArray();
        var level = casters.Sum(c => c.Magic switch
        {
            ClassMagic.Full => c.Level,
            ClassMagic.Artificer => (c.Level + 1) / 2,
            ClassMagic.Half => c.Level / 2,
            ClassMagic.Third => c.Level / 3,
            _ => 0
        });
        return level == 0 ? new int[9] : ClassRules2014.Slots(ClassMagic.Full, level);
    }

    internal static List<ResourcePool> Pools(CharacterSheet s, HeroStats stats)
    {
        var pools = new List<ResourcePool>();
        foreach (var c in s.Classes.Where(x => x.Custom == null))
        {
            int n = c.Level;
            switch (c.Name)
            {
                case "Воин":
                    pools.Add(new("Второе дыхание", 1, true));
                    if (n >= 2) pools.Add(new("Всплеск действий", n >= 17 ? 2 : 1, true));
                    if (n >= 9) pools.Add(new("Упорный", n >= 17 ? 3 : n >= 13 ? 2 : 1, false));
                    break;
                case "Бард": pools.Add(new("Вдохновение барда", Math.Max(1, stats.Mod("Харизма")), n >= 5)); break;
                case "Монах" when n >= 2: pools.Add(new("Ци", n, true)); break;
                case "Чародей" when n >= 2: pools.Add(new("Единицы чародейства", n, false)); break;
                case "Паладин":
                    pools.Add(new("Наложение рук", 5 * n, false));
                    if (n >= 3) pools.Add(new("Божественный канал", 1, true));
                    break;
                case "Жрец" when n >= 2: pools.Add(new("Божественный канал", n >= 18 ? 3 : n >= 6 ? 2 : 1, true)); break;
                case "Друид" when n is >= 2 and < 20: pools.Add(new("Дикий облик", 2, true)); break;
                case "Варвар" when n < 20:
                    pools.Add(new("Ярость", n switch { < 3 => 2, < 6 => 3, < 12 => 4, < 17 => 5, _ => 6 }, false));
                    break;
            }
        }
        if (Life2014.Resilient(s)) pools.Add(new(Life2014.Endurance,1,false));
        if (s.Classes.Any(c => c.Custom == null && c.Subclass == "Дикая магия")) pools.Add(new(Life2014.Chaos,1,false));
        if (s.Classes.Any(c => c.Custom == null && c.Name == "Паладин"))
            pools.Add(new("Божественное чувство",Math.Max(1,1+stats.Mod("Харизма")),false));
        pools.AddRange(ClassAbilities2014.Pools(s,stats));
        foreach (var (key, spell, shortRest) in OriginRules2014.Magic(s))
            if (!spell.Unlimited) pools.Add(new(key, 1, shortRest));
        foreach (var (item, rule) in OriginRules2014.Active(s))
        {
            int uses = rule.UsesMastery ? stats.Mastery : rule.Uses;
            if (uses > 0) pools.Add(new(rule.Resource ?? item.Name, uses, rule.ShortRest));
        }
        foreach (var feat in s.Feats) pools.AddRange(FeatActions2014.ExtraPools(feat, stats.Mastery));
        return pools.Concat(s.ExtraPools).GroupBy(p => p.Name).Select(g => g.MaxBy(p => p.Max)!).ToList();
    }

    internal static int Recovery(CharacterSheet s) =>
        s.ArcaneRecoveryUsed ? 0 : ((s.Classes.Find(c => c.Custom == null && c.Name == "Волшебник")?.Level ?? 0) + 1) / 2;

    internal static int NaturalRecovery(CharacterSheet s) =>
        s.NaturalRecoveryUsed ? 0 : ((s.Classes.Find(c => c.Custom == null && c.Name == "Друид" &&
            c.Subclass == "Круг земли" && c.Level >= 2)?.Level ?? 0) + 1) / 2;

    internal static bool Rest(CharacterSheet s, bool full, int[]? recovery = null, int[]? natural = null)
    {
        var stats = new HeroStats(s);
        if (Life2014.Dead(s) || full && s.Current == 0) return false;
        if (!full)
        {
            static bool Valid(int[] restored, int budget) => restored.Length == 9 &&
                restored.All(n => n >= 0) && restored.Skip(5).All(n => n == 0) &&
                restored.Select((n,i) => (long)n * (i + 1)).Sum() <= budget;
            recovery ??= new int[9];
            natural ??= new int[9];
            if (!Valid(recovery,Recovery(s)) || !Valid(natural,NaturalRecovery(s)) ||
                s.UsedSlots.Where((n,i) => recovery[i] + natural[i] > n).Any()) return false;
            for (int i = 0; i < 9; i++) s.UsedSlots[i] -= recovery[i] + natural[i];
            s.ArcaneRecoveryUsed |= recovery.Any(n => n > 0);
            s.NaturalRecoveryUsed |= natural.Any(n => n > 0);
        }
        s.Used.Remove("Лекарь · получено лечение");
        s.Used.Remove("Воодушевляющий лидер · получены временные хиты");
        Array.Clear(s.UsedPact);
        foreach (var p in Pools(s, stats))
        {
            if (full || p.ShortRest) s.Used.Remove(p.Name);
            else if (p.Name == "Единицы чародейства" && s.Classes.Any(c => c.Name == "Чародей" && c.Level == 20))
                s.Used[p.Name] = Math.Max(0, s.Used.GetValueOrDefault(p.Name) - 4);
        }
        s.Fields.Remove("Проверки непреклонной ярости");
        foreach (string key in new[] {"Песнь клинка","Ярость","Ужасающий облик","Безрассудная атака"})
            s.Fields.Remove("Активно/" + key);
        s.Temporary = Math.Max(full ? 0 : s.Temporary,ClassAbilities2014.RestTempHp(s,stats));
        if (!full) return true;
        s.Fields.Remove(ClassAbilities2014.Ward);
        s.Current = stats.Maximum;
        s.Successes = s.Failures = 0;
        Array.Clear(s.UsedSlots);
        Array.Clear(s.CreatedSlots);
        s.ArcaneRecoveryUsed = s.NaturalRecoveryUsed = false;
        int remaining = Math.Max(1, s.Level / 2);
        foreach (var c in s.Classes.OrderByDescending(c => c.Die))
        {
            int count = Math.Min(remaining, c.Spent);
            c.Spent -= count;
            remaining -= count;
        }
        return true;
    }

    internal static IEnumerable<string> RestChanges(CharacterSheet a, CharacterSheet b)
    {
        if (a.Fields.ContainsKey(ClassAbilities2014.Ward) && !b.Fields.ContainsKey(ClassAbilities2014.Ward))
            yield return "Магическая защита рассеялась. Её можно создать снова.";
        if (a.Current != b.Current) yield return $"Хиты · {a.Current} → {b.Current}";
        if (a.Temporary != b.Temporary) yield return $"Временные хиты · {a.Temporary} → {b.Temporary}";
        if (a.Successes != b.Successes || a.Failures != b.Failures) yield return "Спасброски от смерти сброшены";
        if (a.ArcaneRecoveryUsed != b.ArcaneRecoveryUsed) yield return b.ArcaneRecoveryUsed ?
            "Использовано магическое восстановление" : "Магическое восстановление снова доступно";
        if (a.NaturalRecoveryUsed != b.NaturalRecoveryUsed) yield return b.NaturalRecoveryUsed ?
            "Использовано естественное восстановление" : "Естественное восстановление снова доступно";
        foreach (var c in b.Classes)
            if (a.Classes.Find(x => x.Name == c.Name) is {} prior && prior.Spent != c.Spent)
                yield return $"{c.Name} · {(prior.Spent > c.Spent ? "+" : "−")}{Math.Abs(prior.Spent-c.Spent)}к{c.Die} хитов";
        foreach (var key in a.Used.Keys.Union(b.Used.Keys))
        {
            int restored = a.Used.GetValueOrDefault(key)-b.Used.GetValueOrDefault(key);
            if (restored != 0) yield return $"{key} · +{restored}";
        }
        for (int i=0; i<9; i++)
        {
            if (a.UsedSlots[i] > b.UsedSlots[i]) yield return $"Ячейки {i+1} круга · +{a.UsedSlots[i]-b.UsedSlots[i]}";
            if (a.UsedPact[i] > b.UsedPact[i]) yield return $"Ячейки договора {i+1} круга · +{a.UsedPact[i]-b.UsedPact[i]}";
            if (a.CreatedSlots[i] > b.CreatedSlots[i]) yield return $"Исчезли созданные ячейки {i+1} круга · {a.CreatedSlots[i]}";
        }
        foreach (var sp in a.Spells.Concat(b.Spells).DistinctBy(x => x.Id))
            if (a.Prepared.Contains(sp.Id) != b.Prepared.Contains(sp.Id))
                yield return $"{sp.Name} · {(b.Prepared.Contains(sp.Id) ? "подготовлено" : "снято с подготовки")}";
    }

    internal static string? Error(Hero h)
    {
        var s = h.Sheet!;
        if (string.IsNullOrWhiteSpace(h.Name)) return "Введите имя героя.";
        if (!s.Valid() || s.Level is < 1 or > 20) return "Проверьте класс и уровень героя.";
        if (s.Method == ScoreMethod.Buy && Cost(s.Scores) > 27 ||
            s.Method == ScoreMethod.Standard && !s.Scores.OrderDescending().SequenceEqual(Standard) ||
            s.Scores.Any(n => n is < 1 or > 30)) return "Проверьте распределение характеристик.";
        var stats = new HeroStats(s);
        if (stats.InvalidDice) return "Эффект содержит более 1000 костей. Исправьте или замените компонент.";
        if (s.Classes.Count > 1 && s.Classes.Any(c => !Meets(c, stats.Abilities)))
            return "Проверьте требования всех классов на шаге «Классы».";
        foreach (var field in new[] { "Максимум хитов", "Инициатива", "КД", "Скорость", "Досягаемость", "Тёмное зрение", "Опыт",
            "Текущие хиты", "Временные хиты", "Мастерство", "Пассивное восприятие", "Бонус урона", "Бонус атаки",
            "Атака заклинанием", "СЛ заклинаний" })
            if (s.Get(field).Length > 0 && (!int.TryParse(s.Get(field), out int number) ||
                number < 0 && field is not ("Инициатива" or "Бонус атаки" or "Бонус урона" or "Атака заклинанием") || field == "Максимум хитов" && number == 0))
                return $"Проверьте поле «{field}» или оставьте его пустым.";
        if (s.Number("Текущие хиты") > stats.Maximum) return "Текущие хиты превышают максимум.";
        if (s.Feats.Any(f => f.MinimumLevel > s.Level)) return "Недостаточно уровней для выбранной черты.";
        foreach (var feat in s.Feats)
            if (feat.Rules?.Meets(s, stats) == false)
                return $"«{feat.Name}» требует выполнения условия «{feat.Prerequisites}».";
        foreach (var c in s.Classes)
            if (c.Article != null && c.Level >= c.Profile.SubclassLevels[0] && c.Official == null)
                return $"Выберите подкласс · {c.Name}.";
        return null;
    }
}
