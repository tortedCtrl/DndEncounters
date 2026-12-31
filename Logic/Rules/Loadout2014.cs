using System.Text.RegularExpressions;

namespace DndEncounters;

internal static class Loadout2014
{
    internal static HomebrewEquipment? Base(Gear g) => g.Equipment ?? Equipment2014.Base(g.Item);
    internal static string Category(Gear g) => Base(g)?.Category ?? g.Item.Category;
    internal static bool Weapon(Gear g) => Category(g).Contains("оружие", StringComparison.OrdinalIgnoreCase);
    internal static bool Armor(Gear g) => Category(g).EndsWith("доспех", StringComparison.OrdinalIgnoreCase);
    internal static bool Shield(Gear g) => Category(g) == "Щит";
    internal static bool Large(Gear g) => g.Magic != null || Weapon(g) || Armor(g) || Shield(g);
    internal static bool Equipped(Gear g) => g.Held || g.Worn;
    private static bool Has(Gear g,string property) =>
        Base(g)?.Properties.Replace('ё','е').Contains(property,StringComparison.OrdinalIgnoreCase) == true;
    private static bool Held(Gear g) => Weapon(g) || !Armor(g) && !Shield(g) &&
        (g.Item.Category is "Посох" or "Жезл" or "Волшебная палочка" || g.Item.Effects?.Effects.Any(e => e.When == ItemTrigger.Held) == true);
    internal static bool Wearable(Gear g) => g.Magic?.Consumable != true &&
        (Large(g) || g.Item.Effects?.Effects.Any(e => e.When is ItemTrigger.Worn or ItemTrigger.Held) == true);
    private static bool Two(Gear g) => Weapon(g) && Has(g,"двуручное");
    internal static bool Left(Gear g) => Equipped(g) && (Shield(g) || g.Held && (g.LeftHand || g.Paired || Two(g)));
    private static bool Right(Gear g) => g.Held && !Shield(g) && !g.LeftHand;
    internal static bool Offhand(CharacterSheet s,Gear g) => Weapon(g) && Category(g).Contains("рукопашное") &&
        !Two(g) && (Has(g,"легкое") || s.Feats.Any(f => f.Rules?.DualWielder == true));
    internal static bool Both(CharacterSheet s,Gear g) => Right(g) &&
        (Two(g) || Has(g,"универсальное") && !s.Gear.Any(Left));

    internal static string? Block(CharacterSheet s,Gear g,bool off = false)
    {
        if (!Equipment2014.CanUse(s,g.Item)) return "Нет владения";
        if (!Wearable(g)) return "Этот предмет не экипируется";
        if (off && !Offhand(s,g)) return "Нужно лёгкое рукопашное оружие";
        bool left = Shield(g) || off || Two(g), right = Held(g) && !off;
        foreach (var other in s.Gear.Where(o => o != g && Equipped(o)))
        {
            if (left && Left(other)) return $"Левая рука занята · {other.Item.Name}";
            if (right && Right(other)) return $"Правая рука занята · {other.Item.Name}";
            if (off && Right(other) && !Offhand(s,other) || right && other.LeftHand && Weapon(other) && !Offhand(s,g))
                return "Для боя двумя оружиями нужны два лёгких рукопашных оружия или черта «Использование двух оружий»";
        }
        return null;
    }

    internal static void Equip(CharacterSheet s,Gear g,bool off = false)
    {
        if (Block(s,g,off) is {} error) throw new ArgumentException(error);
        bool pair = g.Held && g.Quantity >= 2 && (g.Paired || off != g.LeftHand) && Offhand(s,g);
        if (Armor(g))
        {
            foreach (var old in s.Gear.Where(Armor)) Remove(old);
            s.Active.RemoveAll(p => p.BookId == 60);
        }
        g.Paired = pair;
        g.LeftHand = off && !pair;
        g.Held = Held(g);
        g.Worn = !g.Held;
    }

    internal static void Remove(Gear g) => g.Worn = g.Held = g.LeftHand = g.Paired = false;

    internal static void Release(Gear g,bool left)
    {
        if (!g.Paired) return;
        g.Paired = false;
        g.LeftHand = !left;
    }

    // Старые листы могли содержать несколько предметов в одной руке.
    internal static void Normalize(CharacterSheet s)
    {
        var items = s.Gear.Where(g => Equipped(g) && (Weapon(g) || Armor(g) || Shield(g) || Held(g)))
            .Select(g => (Gear:g, Off:g.LeftHand, Pair:g.Paired)).ToList();
        foreach (var (gear,_,_) in items) Remove(gear);
        foreach (var (gear,off,pair) in items)
        {
            if (Block(s,gear,off) == null) Equip(s,gear,off);
            else if (!off && Block(s,gear,true) == null) Equip(s,gear,true);
            if (pair && gear.Quantity >= 2 && Right(gear) && Block(s,gear,true) == null) Equip(s,gear,true);
        }
    }

    internal static int Strength(Gear g) => Armor(g) && int.TryParse(Regex.Match(Base(g)?.Properties ?? "",
        @"Сил(?:а)?\s+(\d+)", RegexOptions.IgnoreCase).Groups[1].Value,out int n) ? n : 0;
    internal static bool Slowed(CharacterSheet s,Gear g,int strength) =>
        strength < Strength(g) && !(s.Race is { Edition:2014, Name:"Дварф" }) &&
        !s.Classes.Any(c => c.Custom == null && c.Subclass == "Бронник" && c.Level >= 3);

    internal record Rider(string Name,int Count,int Sides,string Type);
    internal static IEnumerable<Rider> OnHit(CharacterSheet s,Gear g)
    {
        int rogue = ClassAbilities2014.Level(s,"Плут");
        if (rogue > 0 && (Has(g,"фехтовальное") || Category(g).Contains("дальнобойное")))
            yield return new("Скрытая атака",(rogue+1)/2,6,"как у оружия");
        if (s.Classes.Find(c => c.Name == "Жрец" && c.Custom == null) is { Level: >= 8 } cleric)
        {
            string? type = cleric.Subclass switch
            {
                "Домен жизни" or "Домен сумерек" => "излучение",
                "Домен бури" => "звук", "Домен войны" => "как у оружия",
                "Домен обмана" => "яд", "Домен смерти" => "некротическая энергия",
                "Домен природы" => "огонь, холод или электричество",
                "Домен кузни" => "огонь", "Домен порядка" => "психическая энергия",
                _ => null
            };
            if (type != null) yield return new("Божественный удар",cleric.Level >= 14 ? 2 : 1,8,type);
        }
    }

    internal record Strike(string Ability,int Bonus,SpellRoll? Damage,bool GreatWeapon,int ExtraDice,int CriticalAt,bool Smite)
    {
        internal Rider[] Additional { get; init; } = [];
        internal (string Formula,long Total) Roll(bool critical, Func<int,int>? die = null)
        {
            if (Damage == null) return ("Урон не указан",0);
            die ??= sides => Random.Shared.Next(1,sides+1);
            var amount = Damage.Amount;
            var dice = new List<int>();
            var count = critical ? 2 * amount.DiceCount + ExtraDice : amount.DiceCount;
            for (int i=0;i<count;i++)
            {
                int value = die(amount.DieSides);
                dice.Add(GreatWeapon && value <= 2 ? die(amount.DieSides) : value);
            }
            int extra = Smite ? critical ? 2 : 1 : 0;
            int radiant = Enumerable.Range(0,extra).Sum(_ => die(8));
            string formula = $"{count}к{amount.DieSides} {amount.Constant:+0;-0;+0}" + (Smite ? $" + {extra}к8 излучения" : "");
            long total = (long)dice.Sum()+amount.Constant+radiant;
            foreach (var rider in Additional)
            {
                int n = (critical ? 2 : 1)*rider.Count;
                formula += $" + {n}к{rider.Sides} ({rider.Type})";
                total += Enumerable.Range(0,n).Sum(_ => die(rider.Sides));
            }
            return (formula,Math.Max(0L,total));
        }
    }

    internal static bool Throwable(Gear g) => Weapon(g) && Has(g,"метательное");
    internal static Strike? Unarmed(CharacterSheet s)
    {
        bool style = Progression2014.Style(s,"Сражение голыми руками");
        int monk = ClassAbilities2014.Level(s,"Монах");
        if (s.Gear.Any(g => Equipped(g) && (Armor(g) || Shield(g) || Weapon(g) &&
            !(g.Item.Name == "Короткий меч" || Category(g).StartsWith("Простое рукопашное") && !Has(g,"тяжелое") && !Two(g))))) monk = 0;
        if (!style && monk == 0) return null;
        var stats = new HeroStats(s);
        int sides = monk switch { >=17 => 10, >=11 => 8, >=5 => 6, >=1 => 4, _ => 0 };
        int fighter = style ? s.Gear.Any(g => Equipped(g) && (Weapon(g) || Shield(g))) ? 6 : 8 : 0;
        int str = stats.Mod("Сила"), dex = stats.Mod("Ловкость");
        bool agile = monk > 0 && dex > str && dex + sides/2 >= str + fighter/2;
        int mod = agile ? dex : str;
        int die = agile ? sides : Math.Max(sides,fighter);
        int wraps = s.Gear.Where(g=>g.Magic?.Number==7161 && MagicItems2014.Active(g))
            .Select(g=>g.Magic!.WeaponBonus).DefaultIfEmpty().Max();
        var roll = new SpellRoll(SpellRollKind.Damage,new(stats.Value(SelfParameter.DamageBonus,mod)+wraps,null,1,die),DamageType.Bludgeoning);
        return new(agile ? "Ловкость" : "Сила",stats.Value(SelfParameter.Attack,mod+stats.Mastery)+wraps,roll,false,0,
            CriticalThreshold(s),false);
    }

    private static int CriticalThreshold(CharacterSheet s) =>
        ClassAbilities2014.Level(s,"Чемпион") switch { >=15 => 18, >=3 => 19, _ => 20 };

    internal static Strike Attack(CharacterSheet s,Gear g,bool power = false,bool thrown = false,bool off = false)
    {
        if (!g.Held || !Weapon(g) || !Equipment2014.CanUse(s,g.Item) || g.Item.RequiresAttunement && !g.Attuned)
            throw new ArgumentException("Для атаки экипируйте доступное оружие.");
        var stats = new HeroStats(s);
        bool ranged = Category(g).Contains("дальнобойное");
        if (thrown && !Throwable(g)) throw new ArgumentException("Оружие не имеет свойства «Метательное».");
        thrown |= ranged && Throwable(g);
        bool melee = !ranged && !thrown;
        bool monk = s.Classes.Any(c => c.Custom == null && c.Name == "Монах") && !s.Gear.Any(x => x.Worn && (Armor(x) || Shield(x))) &&
            !ranged && (g.Item.Name == "Короткий меч" || Category(g).StartsWith("Простое") && !Has(g,"тяжелое") && !Two(g));
        string ability = ranged || (monk || Has(g,"фехтовальное")) && stats.Mod("Ловкость") > stats.Mod("Сила") ? "Ловкость" : "Сила";
        if (g.Magic != null && ClassAbilities2014.Level(s,"Боевой кузнец") >= 3 && stats.Mod("Интеллект") > stats.Mod(ability)) ability = "Интеллект";
        int mod = stats.Mod(ability);
        bool trained = Base(g) is {} item && Equipment2014.Rank(s,item) > 0;
        power &= trained && stats.PowerAttack(g.Item);
        int hit = stats.Value(SelfParameter.Attack, mod + (trained ? stats.Mastery : 0)) +
            (ranged && Progression2014.Style(s,"Стрельба") ? 2 : 0) - (power ? 5 : 0);
        bool both = !thrown && Both(s,g);
        if ((g.LeftHand || g.Paired && off) && !Progression2014.Style(s,"Сражение двумя оружиями")) mod = Math.Min(0,mod);
        int bonus = stats.Value(SelfParameter.DamageBonus,mod) + (power ? 10 : 0);
        if (g.Magic is { WeaponBonus: > 0 } weapon) { hit += weapon.WeaponBonus; bonus += weapon.WeaponBonus; }
        if (Base(g)?.Name is "Длинный лук" or "Короткий лук")
            bonus += s.Gear.Where(MagicItems2014.Active).Select(x=>x.Magic!.BowDamage).DefaultIfEmpty().Max();
        if (thrown && Progression2014.Style(s,"Сражение метательным оружием")) bonus += 2;
        if (!ranged && !both && !g.Paired && Progression2014.Style(s,"Дуэлянт") && !s.Gear.Any(o => o != g && Weapon(o) && o.Held)) bonus += 2;
        SpellRoll? damage = null;
        int barbarian = ClassAbilities2014.Level(s,"Варвар");
        if (barbarian > 0 && melee && ability == "Сила" && s.Get("Активно/Ярость") == "1" &&
            !s.Gear.Any(x => x.Worn && Category(x) == "Тяжёлый доспех")) bonus += barbarian >= 16 ? 4 : barbarian >= 9 ? 3 : 2;
        if (stats.Dancing && melee && ClassAbilities2014.Level(s,"Песнь клинка") >= 14)
            bonus += Math.Max(1,stats.Mod("Интеллект"));
        if ((g.Item.Roll ?? Base(g)?.Roll) is { Kind:SpellRollKind.Damage } roll)
        {
            int sides = roll.Amount.DieSides;
            if (both && int.TryParse(Regex.Match(Base(g)?.Properties ?? "",@"универсальное\s*\(1[кd](\d+)",RegexOptions.IgnoreCase)
                .Groups[1].Value,out var alt) && SpellRoll.Sides.Contains(alt)) sides = alt;
            if (monk)
            {
                int level = s.Classes.First(c => c.Name == "Монах").Level;
                sides = Math.Max(sides,level >= 17 ? 10 : level >= 11 ? 8 : level >= 5 ? 6 : 4);
            }
            damage = stats.AdjustDamageDice(roll with
                { Amount = roll.Amount with { DieSides = sides, Constant = roll.Amount.Constant + bonus } },
                SelfParameter.WeaponDamageDice);
        }
        return new(ability,hit,damage,!ranged && both && Progression2014.Style(s,"Сражение большим оружием"),
            !melee ? 0 : (s.Race is { Edition:2014, Name:"Полуорк" } ? 1 : 0) +
                (barbarian >= 17 ? 3 : barbarian >= 13 ? 2 : barbarian >= 9 ? 1 : 0),
            CriticalThreshold(s),
            melee && ClassAbilities2014.Level(s,"Паладин") >= 11);
    }
}
