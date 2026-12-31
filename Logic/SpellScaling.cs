namespace DndEncounters;

// Effect = 0 обозначает бросок карточки, остальные номера соответствуют строкам «На себя».
public sealed record SpellGrowth(bool BySlot, int Start, int Every, int Effect, int Dice, int Bonus, string? Metric = null, int Base = 0)
{
    internal int Steps(int slot, int level)
    {
        int n = BySlot ? slot : level;
        return n < Start ? 0 : Every == 0 ? 1 : 1 + (n - Start) / Every;
    }

    internal string Describe() =>
        $"{(BySlot ? "Ячейка" : "Уровень героя")} от {Start} · {(Every > 0 ? $"шаг {Every}" : "однократно")}" +
        $" · {(Metric != null ? $"{Metric} от {Base}" : Effect == 0 ? "бросок" : $"эффект №{Effect}")} · костей +{Dice} · число +{Bonus}";
}

internal sealed record SpellResult(SpellRoll? Roll, IReadOnlyList<SelfEffect> Effects, string Metrics)
{
    internal long? RolledHealing { get; init; }
    internal string Preview() => string.Join("\n", new[] { Roll?.Label(), Metrics, Effects.Count == 0 ? null :
        SelfEffects.Describe(Effects, "На себя") }.Where(s => s != null));
}

internal static class SpellScaling
{
    internal static string? Error(HomebrewSpell spell)
    {
        if (spell.Growth == null) return "Не удалось прочитать усиления.";
        foreach (var g in spell.Growth)
        {
            if (g == null || g.Start < 1 || g.Start > (g.BySlot ? 9 : 20) ||
                g.BySlot && (spell.Level == 0 || g.Start <= spell.Level) || g.Every is < 0 or > 20)
                return "Проверьте порог усиления и шаг. Ячейка должна быть выше круга заклинания.";
            if (g.Metric != null)
            {
                if (string.IsNullOrWhiteSpace(g.Metric) || g.Base < 0 || g.Bonus <= 0 || g.Dice != 0 ||
                    spell.Growth.Any(x => x?.Metric == g.Metric && x.Base != g.Base))
                    return "Для своего параметра задайте название, одинаковую базу и положительный шаг прибавки.";
                continue;
            }
            var amount = g.Effect == 0 ? spell.Roll?.Amount : g.Effect < 0 ? null :
                spell.SelfCast?.Effects.ElementAtOrDefault(g.Effect - 1)?.Amount;
            if (amount == null) return "Для усиления нужен бросок или существующий числовой эффект «На себя».";
            if (g.Dice < 0 || g.Bonus < 0 || g.Dice == 0 && g.Bonus == 0 || g.Dice > 0 && amount.DieSides == 0)
                return "Укажите положительную прибавку. Кости можно добавить только к броску с костями.";
            long dice = amount.DiceCount, bonus = amount.Constant;
            foreach (var part in spell.Growth.Where(x => x?.Effect == g.Effect && x.Metric == null && x.Every >= 0 && x.Start > 0))
            {
                dice += (long)part.Dice * part.Steps(9, 20);
                bonus += (long)part.Bonus * part.Steps(9, 20);
            }
            if (dice > SpellRoll.MaxDice || bonus > int.MaxValue) return "Слишком большая прибавка при усилении.";
        }
        return null;
    }

    internal static SpellResult At(this HomebrewSpell spell, int slot, int level)
    {
        if (slot < spell.Level || slot > 9 || spell.Level == 0 && slot != 0 || level is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(slot));
        EffectAmount Scale(EffectAmount a, int index)
        {
            foreach (var rule in spell.Growth.Where(g => g.Metric == null && g.Effect == index))
            {
                var count = rule.Steps(slot, level);
                a = a with { Constant = a.Constant + count * rule.Bonus, DiceCount = a.DiceCount + count * rule.Dice };
            }
            return a;
        }
        var metrics = spell.Growth.Where(g => g.Metric != null).GroupBy(g => g.Metric)
            .Select(group => $"{group.Key} · {group.First().Base + group.Sum(g => (long)g.Bonus * g.Steps(slot, level))}");
        return new(spell.Roll is { } roll ? roll with { Amount = Scale(roll.Amount, 0) } : null,
            spell.EffectsForCast(true).Select((e, i) => e.Amount == null ? e : e with { Amount = Scale(e.Amount, i + 1) }).ToList(),
            string.Join("\n", metrics));
    }

    internal static IEnumerable<(bool Pact, int Rank, int Remaining)> Available(CharacterSheet s, HomebrewSpell spell, bool spend = true)
    {
        if (spell.Level == 0) { yield return (false, 0, 1); yield break; }
        foreach (bool pact in new[] { false, true })
        {
            var slots = HeroRules2014.Slots(s, pact);
            var used = pact ? s.UsedPact : s.UsedSlots;
            for (int i = spell.Level - 1; i < slots.Length; i++)
                if (slots[i] > used[i] || !spend && slots[i] > 0) yield return (pact, i + 1, Math.Max(0, slots[i] - used[i]));
        }
    }

    internal static SpellResult ForCaster(this HomebrewSpell spell,CharacterSheet s,int rank,bool automatic = true,bool other = false,bool zero = false,DamageType? replacement = null,int? fixedDc = null)
    {
        var result = spell.At(rank,s.Level);
        HeroStats? stats = null;
        if (result.Roll is { Kind: SpellRollKind.Damage } damage)
        {
            stats = new HeroStats(s);
            result = result with { Roll = stats.AdjustDamageDice(damage, SelfParameter.SpellDamageDice) };
        }
        if (spell.BookId > 0)
        {
            stats ??= new HeroStats(s);
            var metrics = SpellBook2014.Preview(s, spell, stats, rank, fixedDc);
            result = result with { Metrics = string.Join("\n", new[] { metrics, result.Metrics }.Where(x => x.Length > 0)) };
            if (spell.BookId is 11 or 144 or 145 or 170 or 171 or 173 && result.Roll is { } baseRoll)
                result = result with { Roll = baseRoll with { Amount = baseRoll.Amount with
                    { Constant = baseRoll.Amount.Constant + SpellBook2014.Modifier(s, spell, stats) } } };
        }
        if (!automatic) return result;
        int life = ClassAbilities2014.Level(s,"Домен жизни");
        int bonus = life > 0 && rank > 0 ? 2 + rank : 0;
        bool maximum = life >= 17 || !other && s.Active.Any(p => p.BookId == 158) || ClassAbilities2014.Level(s,"Домен упокоения") >= 1 && (other ? zero : s.Current == 0);
        EffectAmount Heal(EffectAmount a,bool resolve) => a with
        {
            Constant = (int)Math.Min(int.MaxValue,(long)a.Constant + bonus + (resolve && maximum ? (long)a.DiceCount*a.DieSides : 0)),
            DiceCount = maximum && resolve ? 0 : a.DiceCount,
            DieSides = maximum && resolve ? 0 : a.DieSides
        };
        var roll = result.Roll;
        if (roll?.Kind == SpellRollKind.Healing) roll = roll with { Amount = Heal(roll.Amount,false), Maximum = maximum };
        if (roll?.Kind == SpellRollKind.Damage)
        {
            int extra = ClassAbilities2014.SpellBonus(s,spell,replacement ?? roll.DamageType);
            roll = roll with { Amount = roll.Amount with { Constant =
                (int)Math.Clamp((long)roll.Amount.Constant + extra,int.MinValue,int.MaxValue) } };
        }
        return result with
        {
            Roll = roll?.Kind == SpellRollKind.Damage && s.Active.Any(p=>p.Name==WildMagic2014.MaxDamage)
                ? roll with { Maximum=true } : roll,
            Effects = result.Effects.Select(e => e.Parameter == SelfParameter.Healing && e.Amount is {} a ? e with { Amount = Heal(a,true) } : e).ToList()
        };
    }

    internal static SpellResult Cast(CharacterSheet s, HomebrewSpell spell, int rank, bool pact, SheetAutomation? options = null,
        bool other = false,bool zero = false,string metamagic = "",DamageType? element = null,bool free = false,bool discount = false, CharacterSheet? recipient = null, string? condition = null,
        IReadOnlyList<CharacterSheet>? group = null)
    {
        options ??= new();
        if (group != null)
        {
            int limit = SpellBook2014.GroupLimit(spell);
            if (!options.Effects || group.Count == 0 || group.Count > limit ||
                group.Distinct().Count() != group.Count || group.Any(Life2014.Dead))
                throw new ArgumentException($"Выберите от 1 до {limit} разных живых целей.");
            other = true;
            zero = false;
            recipient = null;
        }
        if (!SpellRules2014.Ready(s, spell)) throw new ArgumentException("Сначала подготовьте заклинание.");
        string? pool = null;
        if (free)
        {
            pool = SpellRules2014.FreeCast(s,spell);
            if (pool == null || pact || rank != spell.Level || options.FeatUses && s.Used.GetValueOrDefault(pool) >=
                (pool == "Звёздная карта" ? new HeroStats(s).Mastery : 1))
                throw new ArgumentException("Нет бесплатных применений.");
        }
        else if (!Available(s, spell, options.SpellSlots).Any(o => o.Pact == pact && o.Rank == rank))
            throw new ArgumentException("Нет подходящей ячейки.");
        int cost = Metamagic2014.Validate(s,metamagic,spell,rank,options.FeatUses,element,discount);
        if (options.Effects && spell.BookId == 3938 &&
            (condition == null || !MonsterRules.SkillAbilities.ContainsKey(condition) || new HeroStats(s).Trained(condition)))
            throw new ArgumentException("Выберите навык, которым ещё не владеете.");
        var result = spell.ForCaster(s,rank,options.Effects,other,zero,metamagic == "Преобразованное заклинание" ? element : null).Choose(spell,condition);
        if (metamagic == "Преобразованное заклинание" && result.Roll is {} roll && element is {} type)
            result = result with { Roll = roll with { DamageType = type }, Effects = result.Effects.Select(e =>
                e.Parameter == SelfParameter.Damage && e.DamageTypes.Contains(roll.DamageType!.Value)
                    ? e with { DamageTypes = [type] } : e).ToList() };
        if (options.Effects)
        {
            bool transfer = other && SpellBook2014.SupportsAlly(spell);
            var target = transfer ? recipient : s;
            if (target != null) SpellBook2014.CheckTarget(target, spell);
            var stats = new HeroStats(s);
            if (result.Roll is { Kind:SpellRollKind.Damage, Maximum:true })
                s.Active.RemoveAll(p=>p.Name==WildMagic2014.MaxDamage);
            ClassAbilities2014.Abjure(s,stats,spell.School,rank);
            if (group != null && spell.BookId == 236)
                foreach (var member in group) SpellBook2014.Apply(member,spell,result);
            var applied = target == null ? [] : SpellBook2014.Apply(target, spell, result);
            if (spell.BookId == 155 && condition is "Ослепление" or "Глухота" or "Паралич" or "Отравление")
                if (target != null) CombatConditions.Change(target.Conditions,target.ConditionEnds,condition,true,null);
            // Если бросок карточки дублирует эффект, показываем уже выпавшее значение.
            if (result.Roll is { Kind:SpellRollKind.Healing } heal && !heal.Maximum)
            {
                for (int i = 0; i < applied.Count; i++)
                    if (result.Effects[i].Parameter == SelfParameter.Healing && result.Effects[i].Amount == heal.Amount)
                    {
                        result = result with { RolledHealing = applied[i].Amount!.Constant };
                        break;
                    }
            }
            if (result.Roll?.Kind == SpellRollKind.Healing && result.Effects.All(e => e.Parameter != SelfParameter.Healing))
            {
                var healing = result.Roll.Roll().Total;
                if (group != null)
                {
                    foreach (var member in group)
                    {
                        bool maximize = member.Active.Any(p => p.BookId == 158) ||
                            member.Current == 0 && ClassAbilities2014.Level(s,"Домен упокоения") >= 1;
                        long amount = maximize ? (result.Roll with { Maximum = true }).Roll().Total : healing;
                        new HeroStats(member).ChangeHealth((int)Math.Clamp(amount,0,int.MaxValue),false);
                    }
                }
                if (!other) stats.ChangeHealth((int)Math.Clamp(healing,0,int.MaxValue),false);
                else if ((group == null || group.Any(member => member != s)) && rank > 0 && ClassAbilities2014.Level(s,"Домен жизни") >= 6) stats.ChangeHealth(2+rank,false);
                result = result with { RolledHealing = healing };
            }
        }
        if (cost > 0) s.Used[SpellRules2014.Points] = s.Used.GetValueOrDefault(SpellRules2014.Points) + cost;
        if (discount && metamagic.Length>0 && options.FeatUses)
            s.Used[Metamagic2014.Boons] = s.Used.GetValueOrDefault(Metamagic2014.Boons)+1;
        if (pool != null && options.FeatUses) s.Used[pool] = s.Used.GetValueOrDefault(pool)+1;
        if (!free && rank > 0 && options.SpellSlots) (pact ? s.UsedPact : s.UsedSlots)[rank - 1]++;
        return result;
    }
}
