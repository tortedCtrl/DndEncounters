using static DndEncounters.SelfParameter;

namespace DndEncounters;

// Итоговые параметры каждый раз строятся от исходных. Броски живут вместе с эффектом.
internal sealed class HeroStats
{
    private readonly CharacterSheet sheet;
    internal readonly Dictionary<string, int> Abilities = [];
    internal readonly List<SelfEffect> Effects = [];
    internal readonly int Mastery, Maximum, InitiativeBonus, Armor;
    internal readonly string SizeName;
    private readonly HashSet<string> trained = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> expertise = [];
    private readonly int passiveBonus;
    internal int WalkingSpeed { get; }
    internal int BaseSpeed { get; }
    internal int BaseArmor { get; }
    internal bool Dancing { get; }
    internal int ConcentrationBonus => Saving("Телосложение") + (Dancing ? Math.Max(1,Mod("Интеллект")) : 0);
    private int UniversalSaveBonus => (sheet.Concentrating && ClassAbilities2014.Level(sheet,"Военная магия") >= 10 ? 2 : 0)
        + (ClassAbilities2014.Level(sheet,"Изобретатель") >= 20 ? sheet.Gear.Count(g => g.Attuned && g.Item.RequiresAttunement) : 0);
    internal int DeathSaveBonus => Value(Save,UniversalSaveBonus + (ClassAbilities2014.Level(sheet,"Монах") >= 14 ? Mastery : 0),"Смерть");
    internal bool AdvantageOnSave(string ability, bool againstEffect = false) =>
        Effects.Any(e => (e.Parameter == SaveAdvantage || againstEffect && e.Parameter == SaveAdvantageVsEffect)
            && (e.Choice == "Все" || e.Choice == ability));
    internal bool ConcentrationAdvantage => AdvantageOnSave("Телосложение") || sheet.Feats.Any(f => f.Rules?.ConcentrationAdvantage == true);
    internal bool PowerAttack(HomebrewItem item) =>
        item.Category.Contains("дальнобойное оружие") && sheet.Feats.Any(f => f.Rules?.RangedAttack == true) ||
        item.Category.Contains("рукопашное оружие") && item is HomebrewEquipment weapon &&
        weapon.Properties.Replace('ё', 'е').Contains("тяжелое", StringComparison.OrdinalIgnoreCase) &&
        sheet.Feats.Any(f => f.Rules?.HeavyAttack == true);

    internal int Movement(string name)
    {
        var race = OriginRules2014.Selected(sheet);
        int distance = race?.Movement.GetValueOrDefault(name) ?? 0;
        if (name == "Лазание" && sheet.Active.Any(p => p.BookId == 226)) distance = WalkingSpeed;
        if (name == "Полёт" && race?.LightArmorFlight == true &&
            sheet.Gear.Any(g => Equipment2014.CanUse(sheet, g.Item) && g.Worn && g.Item.Category is "Средний доспех" or "Тяжёлый доспех")) distance = 0;
        if (distance == -1) distance = WalkingSpeed;
        if (sheet.Gear.Any(g => MagicItems2014.RingActive(g) && g.RingUnlocked &&
            (g.RingPlane, name) is ("Вода","Плавание") or ("Воздух","Полёт")))
            distance = Math.Max(distance,WalkingSpeed);
        if (sheet.Gear.Any(g => g.Magic?.MatchSpeed == name && MagicItems2014.Active(g) && Equipment2014.CanUse(sheet,g.Item)))
            distance = Math.Max(distance,WalkingSpeed);
        if (name == "Полёт" && ClassAbilities2014.Level(sheet,"Штормовое колдовство") >= 18) distance = Math.Max(60,distance);
        if (name == "Плавание" && ClassAbilities2014.Level(sheet,"Бездонный") >= 1) distance = Math.Max(40,distance);
        return distance;
    }
    internal int Darkvision { get; }
    internal bool InvalidDice { get; private set; }

    internal HeroStats(CharacterSheet s)
    {
        sheet = s;
        void Add(Guid id, IEnumerable<SelfEffect>? source)
        {
            if (source == null) return;
            foreach (var e in source)
            {
                if (e.Amount is not { DiceCount: > 0 } a) { Effects.Add(e); continue; }
                if (a.DiceCount > SpellRoll.MaxDice) { InvalidDice = true; continue; }
                var key = $"{id}/{e.Parameter}/{e.Choice}/{e.When}/{a}";
                if (!s.Rolls.TryGetValue(key, out var value)) s.Rolls[key] = value = Roll(a);
                Effects.Add(e with { Amount = new(value, a.Modifier) });
            }
        }
        foreach (var origin in new CharacterOrigin?[] { s.Race, s.Background }.Concat(s.Feats))
            if (origin != null) Add(origin.Id, origin.PermanentEffects?.Effects);
        var usableGear = s.Gear.Where(g => Equipment2014.CanUse(s, g.Item)).ToList();
        foreach (var ring in usableGear.Where(MagicItems2014.RingActive))
        {
            DamageType? type = ring.RingPlane switch
            {
                "Огонь" => DamageType.Fire,
                "Воздух" when ring.RingUnlocked => DamageType.Lightning,
                "Земля" when ring.RingUnlocked => DamageType.Acid,
                _ => null
            };
            if (type.HasValue)
                Effects.Add(new() { Parameter = type == DamageType.Fire && ring.RingUnlocked ? Immunity : Resistance,
                    DamageTypes = [type.Value] });
        }
        var relics = usableGear.Where(MagicItems2014.Active).Select(g=>g.Magic!).DistinctBy(m=>m.Id).ToArray();
        foreach (var group in usableGear.GroupBy(g => g.Item.Id))
        {
            var item = group.First().Item;
            if (item is HomebrewMagicItem { UnarmoredOnly: true } &&
                usableGear.Any(g => Loadout2014.Equipped(g) && (Loadout2014.Armor(g) || Loadout2014.Shield(g)))) continue;
            var usable = group.Where(g => !item.RequiresAttunement || g.Attuned).ToList();
            Add(item.Id, item.EquippedEffects(usable.Any(g => g.Worn), usable.Any(g => g.Held), usable.Any(g => g.Attuned)));
        }
        foreach (var a in s.Active)
        {
            if (s.Gear.Any(g => g.Item.Id == a.Id && !Equipment2014.CanUse(s, g.Item))) continue;
            if (s.Gear.Any(g => g.ArtifactResults.Any(pair => pair.Value.EffectId == a.Id &&
                (!usableGear.Contains(g) || g.Item.RequiresAttunement && !g.Attuned ||
                 !Loadout2014.Equipped(g) && g.Magic?.Powers.Any(p=>p.Id==pair.Key && p.Equipped)==true)))) continue;
            Add(a.Id, a.Effects);
        }

        for (int i = 0; i < 6; i++) Abilities[MonsterRules.AbilityNames[i]] = s.Scores[i] + s.Increases[i];
        if (s.Classes.Any(c => c.Custom == null && c.Subclass == "Скаут"))
        {
            trained.UnionWith(["Природа","Выживание"]);
            expertise.UnionWith(["Природа","Выживание"]);
        }
        if (s.Classes.Any(c => c.Custom == null && c.Subclass == "Домен магии")) trained.Add("Магия");
        if (s.Classes.Any(c => c.Custom == null && c.Subclass == "Домен знаний"))
        {
            foreach (var skill in s.Fields.Where(f => f.Key is "Знания/1" or "Знания/2").Select(f => f.Value))
                if (skill is "История" or "Магия" or "Природа" or "Религия") { trained.Add(skill); expertise.Add(skill); }
        }
        int Level(string name) => ClassAbilities2014.Level(s,name);
        Effects.AddRange(ClassAbilities2014.Defenses(s));
        if (ClassAbilities2014.Invocation(s,"Обманчивое влияние")) trained.UnionWith(["Обман","Убеждение"]);
        if (Level("Монах") >= 14) trained.UnionWith(MonsterRules.AbilityNames);
        if (Level("Плут") >= 15 || Level("Самурай") >= 7 || Level("Сумрачный охотник") >= 7) trained.Add("Мудрость");
        if (Level("Путь пьяного мастера") >= 3 || Level("Песнь клинка") >= 2) trained.Add("Выступление");
        if (Level("Путь милосердия") >= 3) trained.UnionWith(["Проницательность","Медицина"]);
        if (Level("Варвар") >= 20)
            foreach (var a in new[] {"Сила","Телосложение"}) Abilities[a] = Math.Min(24,Abilities[a]+4);
        var race = OriginRules2014.Selected(s);
        int initiative = 0, speed = 0, hpPerLevel = 0;
        foreach (var (item, rule) in OriginRules2014.Active(s))
        {
            void Increase(string key, int amount)
            {
                if (!Abilities.TryGetValue(key, out int score)) return;
                Abilities[key] = item is HomebrewFeat ? Math.Max(score, Math.Min(score + amount, 20)) : score + amount;
            }
            foreach (var (key, amount) in rule.Bonuses) Increase(key, amount);
            trained.UnionWith(rule.Skills);
            foreach (var option in rule.Options(s, item))
            {
                var value = s.Get(option.Key);
                if (!option.Values.Contains(value)) continue;
                if (option.Bonus > 0)
                {
                    Increase(value, option.Bonus);
                    if (rule.SaveChoice) trained.Add(value);
                }
                else if (option.Kind == OriginRules2014.OptionKind.Resistance && DamageTypes.Parse(value) is { } type)
                    Effects.Add(new SelfEffect { Parameter = Resistance, DamageTypes = [type] });
                else if (option.Kind == OriginRules2014.OptionKind.Skill) trained.Add(value);
                else if (option.Kind == OriginRules2014.OptionKind.Expertise) expertise.Add(value);
            }
            initiative += rule.Initiative;
            passiveBonus += rule.Passive;
            speed += rule.ExtraSpeed;
            hpPerLevel += rule.HpPerLevel;
            foreach (var (parameter, types) in new[] { (Resistance, rule.Resistances), (Immunity, rule.Immunities) })
                if (types.Length > 0) Effects.Add(new SelfEffect { Parameter = parameter,
                    DamageTypes = types.Select(DamageTypes.Parse).OfType<DamageType>().ToArray() });
        }
        var adjusted = Abilities.ToDictionary(p => p.Key, p => Value(Ability, p.Value, p.Key));
        foreach (var relic in relics)
            if (relic.CappedAbility is {} stat && adjusted.TryGetValue(stat,out var value) && value < 20)
                adjusted[stat] = Math.Min(20,value+2);
        foreach (var relic in relics)
            foreach (var (stat,floor) in relic.Minimum)
                if (adjusted.ContainsKey(stat)) adjusted[stat] = Math.Max(adjusted[stat],floor);
        Abilities = adjusted;
        Mastery = Value(Proficiency, s.Number("Мастерство", ClassRules2014.Proficiency(Math.Max(1, s.Level))));
        if (Level("Дуэлянт") >= 3) initiative += Mod("Харизма");
        if (Level("Военная магия") >= 2 || Level("Магия хронургии") >= 2) initiative += Mod("Интеллект");
        if (Level("Сумрачный охотник") >= 3) initiative += Mod("Мудрость");
        if (Level("Скаут") >= 9) speed += 10;
        if (Progression2014.Style(s,"Сражение вслепую")) Effects.Add(new() { Parameter = Sense, Choice = "Слепое зрение", Amount = new(10),Operation = SelfOperation.Set });
        Dancing = Level("Песнь клинка") >= 2 && s.Get("Активно/Песнь клинка") == "1" &&
            !usableGear.Any(g => g.Worn && Loadout2014.Category(g) is "Средний доспех" or "Тяжёлый доспех" or "Щит" || g.Held && Loadout2014.Both(s,g));
        if (Dancing) speed += 10;
        if (Level("Варвар") > 0 && s.Get("Активно/Ярость") == "1" && !usableGear.Any(g => g.Worn && Loadout2014.Category(g) == "Тяжёлый доспех"))
            Effects.Add(new() { Parameter = Resistance,DamageTypes =
                Level("Путь тотемного воина") >= 3 && s.Get("Умения/Варвар/Тотемный дух/0") == "Медведь" ?
                Enum.GetValues<DamageType>().Where(t => t != DamageType.Psychic).ToArray() : [DamageType.Bludgeoning,DamageType.Piercing,DamageType.Slashing] });
        InitiativeBonus = Value(Initiative, s.Number("Инициатива", Check("Ловкость") + initiative + (race?.InitiativeMastery == true ? Mastery : 0)));
        BaseSpeed = race?.Speed ?? s.Race?.Speed ?? 30;
        WalkingSpeed = Value(Speed, s.Number("Скорость", BaseSpeed + speed), "Ходьба");
        if (usableGear.Any(g => g.Worn && Loadout2014.Slowed(s,g,Abilities["Сила"]))) WalkingSpeed = Math.Max(0,WalkingSpeed-10);
        if (s.Classes.FirstOrDefault(c => c.Custom == null && c.Name == "Монах" && c.Level >= 2) is {} monk &&
            !usableGear.Any(g => (g.Worn || g.Held) && (Loadout2014.Armor(g) || Loadout2014.Shield(g))))
            WalkingSpeed += 10 + 5 * Math.Max(0,(monk.Level - 2) / 4);
        if (s.Classes.Any(c => c.Custom == null && c.Name == "Варвар" && c.Level >= 5) &&
            !usableGear.Any(g => g.Worn && Loadout2014.Category(g) == "Тяжёлый доспех")) WalkingSpeed += 10;
        Darkvision = s.Number("Тёмное зрение", race?.Vision ?? s.Race?.Darkvision ?? 0);
        if (Level("Сумрачный охотник") >= 3) Darkvision = Darkvision == 0 ? 60 : Darkvision + 30;
        if (ClassAbilities2014.Invocation(s,"Дьявольский взгляд")) Darkvision = Math.Max(120,Darkvision);
        if (Level("Теневая магия") >= 1) Darkvision = Math.Max(120,Darkvision);
        if (Level("Домен сумерек") >= 1) Darkvision = Math.Max(300,Darkvision);
        if (relics.Any(r=>r.Number==198) && s.Race?.Name != "Дварф")
        {
            Darkvision = Math.Max(60,Darkvision);
            Effects.Add(new() { Parameter=Resistance, DamageTypes=[DamageType.Poison] });
        }
        var hp = (int)Math.Min(int.MaxValue, s.Classes.SelectMany(c => c.Dice).Sum(n => Math.Max(1L, n + (long)Mod("Телосложение"))));
        hp += s.Classes.Where(c => c.Custom == null && c.Subclass == "Наследие драконьей крови").Sum(c => c.Level);
        foreach (var item in usableGear.Where(g => g.Magic is { Edition:2014 } m &&
            (m.HitPointsWhileAttuned ? g.Attuned : g.Worn && (!m.RequiresAttunement || g.Attuned)))
            .Select(g => g.Magic!).DistinctBy(m => m.Number))
        {
            int extraHp = item.WornHitPoints + item.HitPointsPerLevel * s.Level;
            if (extraHp != 0) Effects.Add(new() { Parameter = MaxHitPoints, Operation = SelfOperation.Increase, Amount = new(extraHp) });
        }
        Maximum = (int)Math.Clamp((long)Value(MaxHitPoints, s.Number("Максимум хитов", hp + hpPerLevel * s.Level)) +
            s.Number("Поправка хитов"), 1, int.MaxValue);
        var dex = Mod("Ловкость");
        int ac = 10 + dex, bonus = race?.Armor ?? 0;
        var unarmored = s.Classes.FirstOrDefault(c => c.Custom == null && c.Name is "Монах" or "Варвар");
        bool shield = usableGear.Any(g => Loadout2014.Shield(g) && (g.Held || g.Worn));
        if (!shield && s.Feats.Any(f => f.Rules?.DualWielder == true) &&
            usableGear.Where(g => g.Held && Loadout2014.Offhand(s,g)).Sum(g => g.Paired ? 2 : 1) >= 2)
            bonus++;
        bool armored = usableGear.Any(g => g.Worn && Loadout2014.Armor(g));
        if (Dancing) bonus += Math.Max(1,Mod("Интеллект"));
        if (Level("Военная магия") >= 10 && s.Concentrating) bonus += 2;
        if (Level("Домен кузни") >= 6 && usableGear.Any(g => g.Worn && Loadout2014.Category(g) == "Тяжёлый доспех")) bonus++;
        if (armored && Progression2014.Style(s,"Оборона")) bonus++;
        if (!armored && s.Classes.Any(c => c.Custom == null && c.Subclass == "Наследие драконьей крови")) ac = Math.Max(ac,13+dex);
        int mediumLimit = s.Feats.Any(f => f.Rules?.MediumArmorMaster == true) ? 3 : 2;
        if (!armored)
        {
            if (unarmored?.Name == "Варвар") ac = Math.Max(ac,10+dex+Mod("Телосложение"));
            if (unarmored?.Name == "Монах" && !shield) ac = Math.Max(ac,10+dex+Mod("Мудрость"));
        }
        bool shieldCounted = false;
        foreach (var g in usableGear.Where(g => Loadout2014.Base(g) != null && (g.Worn || g.Held && Loadout2014.Shield(g))))
        {
            var armor = Loadout2014.Base(g)!;
            if (!int.TryParse(armor.ArmorClass, out int n) || armor.Effects?.Effects.Any(e => e.Parameter == ArmorClass) == true) continue;
            if (armor.Category == "Щит")
            {
                if (!shieldCounted) bonus += n;
                shieldCounted = true;
            }
            else if (armor.ArmorClass.TrimStart().StartsWith('+')) bonus += n;
            else ac = n + (armor.Category switch { "Лёгкий доспех" => dex, "Средний доспех" => g.Magic?.FullDexterity == true ? dex : Math.Min(mediumLimit, dex), _ => 0 });
        }
        foreach (var (_, rule) in OriginRules2014.Active(s))
            if (rule.NaturalArmor > 0 && (!armored || rule.AllowWornArmor))
                ac = Math.Max(ac, rule.NaturalArmor + (rule.ArmorAbility == null ? 0 : Mod(rule.ArmorAbility)));
        if (!armored && s.Active.Any(p => p.BookId == 60)) ac = Math.Max(ac, 13 + dex);
        if (!armored)
            foreach (var relic in relics.Where(r=>r.UnarmoredBase>0)) ac = Math.Max(ac,relic.UnarmoredBase+dex);
        if (race?.FixedArmor == true) ac = race.NaturalArmor;
        BaseArmor = s.Number("КД", ac);
        Armor = Value(ArmorClass, BaseArmor + bonus);
        if (s.Active.Any(p => p.BookId == 74)) Armor = Math.Max(16, Armor);
        if (relics.Any(r=>r.Number==206)) WalkingSpeed = Math.Max(30,WalkingSpeed);
        if (s.Active.Any(p => p.BookId == 100)) WalkingSpeed *= 2;
        var sizes = s.Race?.Sizes.Split(',', StringSplitOptions.TrimEntries) ?? ["Средний"];
        var selectedSize = s.Get($"Размер/{s.Race?.Id}");
        SizeName = s.Get("Размер") is { Length: > 0 } size ? size :
            s.Level >= race?.MediumAtLevel ? "Средний" : sizes.Contains(selectedSize) ? selectedSize : sizes[0];
        foreach (var e in Effects.Where(e => e.Parameter == Size))
        {
            int idx = Array.IndexOf(CreatureChoices.Sizes, SizeName);
            SizeName = e.Choice switch
            {
                "На одну категорию больше" => CreatureChoices.Sizes[Math.Min(5, idx + 1)],
                "На одну категорию меньше" => CreatureChoices.Sizes[Math.Max(0, idx - 1)],
                _ => e.Choice!
            };
        }
    }

    internal static int Roll(EffectAmount a, List<string>? report = null)
    {
        if (a.DiceCount > SpellRoll.MaxDice) throw new ArgumentException("Слишком много костей эффекта.");
        long total = a.Constant;
        List<long>? dice = report != null && a.DiceCount > 0 ? [] : null;
        for (int i = 0; i < a.DiceCount; i++)
        {
            long die = Random.Shared.NextInt64(1, (long)a.DieSides + 1);
            total += die;
            dice?.Add(die);
        }
        if (dice != null) report!.Add($"{a.DiceCount}к{a.DieSides} · выпало {string.Join(", ", dice)}");
        return (int)Math.Clamp(total, int.MinValue, int.MaxValue);
    }

    internal int Value(SelfParameter parameter, int initial, string? choice = null)
    {
        long result = parameter switch
        {
            Attack => sheet.Number("Бонус атаки", initial),
            DamageBonus => (long)initial + sheet.Number("Бонус урона"),
            SpellAttack => sheet.Number("Атака заклинанием", initial),
            SpellSaveDc => sheet.Number("СЛ заклинаний", initial),
            _ => initial
        };
        foreach (var e in Effects.Where(e => (e.Parameter == parameter || parameter is Attack or SpellAttack && e.Parameter == HitBonus) && (e.Choice == choice || e.Choice == "Все"))
            .OrderByDescending(e => e.Operation == SelfOperation.Set))
        {
            var n = e.Amount!.Resolve(Abilities);
            result = e.Operation switch
            {
                SelfOperation.Set => n,
                SelfOperation.Increase => result + n,
                SelfOperation.Decrease => result - n,
                _ => result
            };
        }
        return (int)Math.Clamp(result, int.MinValue, int.MaxValue);
    }

    internal SpellRoll AdjustDamageDice(SpellRoll roll, SelfParameter parameter)
    {
        int count = Math.Clamp(Value(parameter,roll.Amount.DiceCount),1,SpellRoll.MaxDice);
        return roll with { Amount = roll.Amount with { DiceCount = count } };
    }

    internal int Mod(string ability) => MonsterRules.AbilityModifier(Abilities.GetValueOrDefault(ability, 10));
    private int Partial(string ability) => ClassAbilities2014.Level(sheet,"Чемпион") >= 7 && ability is "Сила" or "Ловкость" or "Телосложение"
        ? (Mastery+1)/2 : ClassAbilities2014.Level(sheet,"Бард") >= 2 ? Mastery/2 : 0;
    internal int Check(string ability) => Value(AbilityCheck, Mod(ability), ability) + Partial(ability) +
        (ability == "Харизма" && ClassAbilities2014.Level(sheet,"Странник фей") >= 3 ? Math.Max(1,Mod("Мудрость")) : 0);
    internal bool FixedExpertise(string key) => expertise.Contains(key);
    internal bool Expert(string key) => Trained(key) && (sheet.Expertise.Contains(key) || expertise.Contains(key));
    internal bool Trained(string key) => sheet.Skills.Contains(key) || sheet.Saves.Contains(key) || FixedTraining(key);
    internal bool FixedTraining(string key) => trained.Contains(key) ||
        sheet.Background?.Skills.Split(',', StringSplitOptions.TrimEntries).Contains(key, StringComparer.OrdinalIgnoreCase) == true ||
        (sheet.Classes.FirstOrDefault() is { } first && (first.Custom?.Saves ?? first.Article!.Saves)
            .Split(',', StringSplitOptions.TrimEntries).Contains(key)) ||
        Effects.Any(e => e.Parameter is SaveProficiency or SkillProficiency && e.Choice == key);
    internal int Saving(string name) => Value(Save, UniversalSaveBonus + Mod(name) + (Trained(name) ? Mastery : 0) +
        (sheet.Current != 0 && sheet.Classes.Any(c => c.Custom == null && c.Name == "Паладин" && c.Level >= 6) ? Math.Max(1,Mod("Харизма")) : 0), name);
    internal int SkillBonus(string name)
    {
        string a = MonsterRules.SkillAbilities[name];
        int bonus = Check(a);
        if (Trained(name)) bonus += Mastery * (Expert(name) ? 2 : 1) - Partial(a);
        if (name == "Убеждение" && ClassAbilities2014.Level(sheet,"Самурай") >= 7) bonus += Mod("Мудрость");
        return Value(Skill,bonus,name);
    }
    internal int ToolCheck(string ability) => Check(ability)-Partial(ability);
    internal int Passive => Value(PassivePerception, sheet.Number("Пассивное восприятие", 10 + passiveBonus + SkillBonus("Восприятие")));

    internal void Sync(Hero hero)
    {
        hero.MaxHitPoints = Maximum;
        hero.InitiativeBonus = InitiativeBonus;
        hero.Level = sheet.Level;
        sheet.Current = Math.Clamp(sheet.Current ?? Maximum, 0, Maximum);
    }

    internal void ChangeHealth(int amount, bool damage, DamageType? type = null, bool critical = false, bool automatic = true)
    {
        bool Has(SelfParameter p) => type.HasValue && Effects.Any(e => e.Parameter == p && e.DamageTypes.Contains(type.Value));
        var member = new EncounterMember { HitPoints = sheet.Current, MaxHitPoints = Maximum,
            TempHitPoints = sheet.Temporary, Concentrating = sheet.Concentrating };
        int previous = sheet.Current ?? Maximum;
        int temporary = sheet.Temporary;
        if (!damage && Life2014.Dead(sheet)) throw new ArgumentException("Сначала верните героя к жизни.");
        if (damage)
        {
            if (critical && sheet.Gear.Any(g => g.Magic?.NegateCritical == true && MagicItems2014.Active(g) &&
                Equipment2014.CanUse(sheet,g.Item))) critical = false;
            if (automatic && ClassAbilities2014.WardLimit(sheet,this) is > 0 and var maxWard &&
                sheet.Number(ClassAbilities2014.Ward) is > 0 and var ward)
            {
                ward = Math.Min(ward,maxWard);
                sheet.Fields[ClassAbilities2014.Ward] = Math.Max(0,ward-amount).ToString();
                amount = Math.Max(0,amount-ward);
                if (amount == 0) return;
            }
            if (Has(Immunity)) amount = 0;
            if (Has(Resistance)) amount /= 2;
            if (Has(Vulnerability)) amount = (int)Math.Min(int.MaxValue, amount * 2L);
            if (CombatHealth.ApplyDamage(member, amount) is { } check) sheet.Checks.Add(check.Difficulty);
        }
        else CombatHealth.Heal(member, amount);
        sheet.Current = member.HitPoints;
        sheet.Temporary = member.TempHitPoints;
        if (damage) Life2014.Damage(sheet,previous,Maximum,Math.Max(0,amount-temporary),critical,automatic,type);
        if (sheet.Current > 0) sheet.Successes = sheet.Failures = 0;
    }

    internal void EndConcentration()
    {
        sheet.Active.RemoveAll(p => p.Concentration);
        sheet.Concentrating = false;
        sheet.Checks.Clear();
    }

    internal List<SelfEffect> Activate(Guid id, string name, bool concentration, IEnumerable<SelfEffect> source,
        bool apply = true, List<string>? report = null, int bookId = 0)
    {
        var effects = source.Select(e => e with { When = null, Amount = e.Amount is { } a
            ? new EffectAmount(e.Operation == SelfOperation.Set ? Roll(a, report) : Math.Max(0, Roll(a, report)), a.Modifier) : null }).ToList();
        if (!apply) return effects;
        if (concentration) EndConcentration();
        sheet.Active.RemoveAll(p => p.Id == id);
        if (concentration) sheet.Concentrating = true;
        var lasting = effects.Where(e => !SelfEffects.RequiresActivation(e.Parameter)).ToList();
        if (lasting.Count > 0 || concentration || bookId != 0) sheet.Active.Add(new(id, name, concentration, lasting, bookId));
        var stats = new HeroStats(sheet);
        foreach (var e in effects.Where(e => SelfEffects.RequiresActivation(e.Parameter)))
        {
            int amount = (int)Math.Clamp(e.Amount?.Resolve(stats.Abilities) ?? 0, 0, int.MaxValue);
            switch (e.Parameter)
            {
                case Damage: stats.ChangeHealth(amount, true, e.DamageTypes.Length > 0 ? e.DamageTypes[0] : null); break;
                case Healing: stats.ChangeHealth(amount, false); break;
                case TemporaryHitPoints: sheet.Temporary = Math.Max(sheet.Temporary, amount); break;
                case GainCondition:
                    foreach (var nameOfCondition in e.Conditions.Except(stats.Effects.Where(x => x.Parameter == ConditionImmunity)
                        .SelectMany(x => x.Conditions)))
                        CombatConditions.Change(sheet.Conditions,sheet.ConditionEnds,nameOfCondition,false,e.ConditionEnds?.GetValueOrDefault(nameOfCondition));
                    break;
                case RemoveCondition:
                    foreach (var condition in e.Conditions)
                        CombatConditions.Change(sheet.Conditions,sheet.ConditionEnds,condition,true,null);
                    break;
            }
        }
        return effects;
    }
}
