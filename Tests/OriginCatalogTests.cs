using System.Text.Json;

namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void Origins2014_HaveValidSnapshotsAndDistinctSources()
    {
        var books = OriginCatalog.Books;
        Assert.Equal(84, books.Races.Length);
        Assert.Equal(105, books.Feats.Length);
        Assert.Equal(89, books.Backgrounds.Length);
        Assert.Equal(5, books.Backgrounds.Count(x => x.ReferenceOnly));
        var all = books.Races.Cast<CharacterOrigin>().Concat(books.Feats).Concat(books.Backgrounds).ToArray();
        Assert.Equal(all.Length, all.DistinctBy(x => x.Id).Count());
        Assert.Equal(all.Length, all.DistinctBy(x => x.Url).Count());
        foreach (var item in all)
        {
            Assert.Null(item.ValidationError());
            Assert.Equal(2014, item.Edition);
            Assert.StartsWith("https://dnd.su/", item.Url);
            Assert.False(string.IsNullOrWhiteSpace(item.Source));
            Assert.Equal(item.Description, item.DisplayDescription());
            if (item is HomebrewBackground { GrantedFeat: Guid id } bg)
                Assert.Equal(bg.FeatName, books.Feats.Single(f => f.Id == id).Name);
            if (item is HomebrewBackground { ReferenceOnly: true }) continue;
            var variants = item is HomebrewRace race ? race.Subraces : [];
            foreach (var rule in variants.Prepend(Assert.IsType<OriginRules2014>(item.Rules)))
            {
                Assert.All(rule.Bonuses.Keys, name => Assert.Contains(name, MonsterRules.AbilityNames));
                Assert.All(rule.Skills.Concat(rule.SkillOptions), name => Assert.Contains(name, MonsterRules.SkillAbilities.Keys));
                Assert.All(rule.Resistances.Concat(rule.Immunities), type => Assert.NotNull(DamageTypes.Parse(type)));
            }
        }
    }

    [Fact]
    public void Origins2014_SwitchSubraceAndRoundTripWithoutStacking()
    {
        var s = Character(("Воин", 4));
        int hp = new HeroStats(s).Maximum;
        s.Race = OriginCatalog.Books.Races.Single(r => r.Name == "Эльф");
        s.Fields["Подраса"] = "Лесной эльф";
        s.Background = OriginCatalog.Books.Backgrounds.Single(b => b.Name == "Артист");
        s.Feats.AddRange(OriginCatalog.Books.Feats.Where(f => f.Name is "Бдительный" or "Крепкий" or "Подвижный"));
        var stats = new HeroStats(s);
        Assert.Equal(45, stats.WalkingSpeed);
        Assert.Equal(hp + 8, stats.Maximum);
        Assert.Equal(8, stats.InitiativeBonus);
        Assert.True(stats.Trained("Восприятие"));
        Assert.True(stats.Trained("Выступление"));
        Assert.Equal(15, stats.Abilities["Мудрость"]);
        s.Fields["Подраса"] = "Тёмный эльф (дроу)";
        var copy = JsonSerializer.Deserialize<CharacterSheet>(JsonSerializer.Serialize(s))!;
        Assert.True(copy.Valid());
        var changed = new HeroStats(copy);
        Assert.Equal(120, changed.Darkvision);
        Assert.Equal(40, changed.WalkingSpeed);
        Assert.Equal(14, changed.Abilities["Мудрость"]);
        Assert.Equal(15, changed.Abilities["Харизма"]);
        Assert.Equal(16, changed.Abilities["Ловкость"]);
        Assert.Equal(14, copy.Scores[1]);
    }

    [Fact]
    public void Origins2014_AllVariantsAndFeatsCanBuildStats()
    {
        var s = Character(("Бард", 1));
        foreach (var race in OriginCatalog.Books.Races)
        {
            s.Race = race;
            foreach (var name in race.Subraces.Select(x => x.Name).Prepend(""))
            {
                s.Fields["Подраса"] = name;
                var stats = new HeroStats(s);
                Assert.InRange(stats.WalkingSpeed, 25, 40);
                Assert.Contains(stats.SizeName, CreatureChoices.Sizes);
                Assert.True(stats.Armor > 0);
                Assert.True(stats.Movement("Полёт") >= 0);
                Assert.NotNull(SelfEffects.Describe(stats.Effects, "Эффекты"));
            }
        }
        s.Race = null;
        foreach (var bg in OriginCatalog.Books.Backgrounds.Where(x => !x.ReferenceOnly))
        {
            s.Background = bg;
            var stats = new HeroStats(s);
            Assert.All(bg.Rules!.Skills, name => Assert.True(stats.Trained(name)));
            Assert.NotEmpty(bg.Equipment);
            Assert.NotEmpty(bg.Feature);
        }
        foreach (var feat in OriginCatalog.Books.Feats)
        {
            s.Feats = [feat];
            var stats = new HeroStats(s);
            Assert.All(HeroRules2014.Pools(s, stats), pool => Assert.True(pool.Max > 0));
        }
    }

    [Fact]
    public void Origins2014_MagicAndPoolsFollowLevelsAndRest()
    {
        var s = Character(("Воин", 1));
        s.Race = OriginCatalog.Books.Races.Single(r => r.Name == "Тифлинг");
        Assert.True(Assert.Single(OriginRules2014.Magic(s)).Spell.Unlimited);
        HeroRules2014.Advance(s, s.Classes[0]);
        HeroRules2014.Advance(s, s.Classes[0]);
        var spell = Assert.Single(OriginRules2014.Magic(s), x => !x.Spell.Unlimited);
        Assert.Equal("Адское возмездие", spell.Spell.Name);
        s.Used[spell.Key] = 1;
        Assert.True(HeroRules2014.Rest(s, false));
        Assert.Equal(1, s.Used[spell.Key]);
        Assert.True(HeroRules2014.Rest(s, true));
        Assert.False(s.Used.ContainsKey(spell.Key));
        s.Race = null;
        Assert.Empty(OriginRules2014.Magic(s));
    }

    [Fact]
    public void Origins2014_FlexibleBonusesCannotStackAndPrerequisitesUpdate()
    {
        var s = Character(("Бард", 1));
        s.Race = OriginCatalog.Books.Races.First(r => r.Rules!.Flexible);
        var rules = s.Race.Rules!;
        var options = rules.Options(s, s.Race).ToArray();
        s.Fields[options[1].Key] = s.Fields[options[2].Key] = "Сила";
        s.Scores[0] = 11;
        var feat = OriginCatalog.Books.Feats.Single(f => f.Name == "Борец");
        Assert.Equal(13, new HeroStats(s).Abilities["Сила"]);
        Assert.True(feat.Rules!.Meets(s, new HeroStats(s)));
        s.Fields[options[0].Key] = options[0].Values.Last();
        Assert.Equal(12, new HeroStats(s).Abilities["Сила"]);
        Assert.False(feat.Rules.Meets(s, new HeroStats(s)));
    }

    [Fact]
    public void Origins2014_WeaponAndArmorConditions()
    {
        var s = Character(("Бард", 1));
        s.Feats.AddRange(OriginCatalog.Books.Feats.Where(f => f.Name is "Боевой заклинатель" or
            "Использование двух оружий" or "Меткий стрелок" or "Мастер большого оружия"));
        var sword = new HomebrewEquipment { Name = "Меч", Category = "Воинское рукопашное оружие" };
        var stats = new HeroStats(s);
        Assert.True(stats.ConcentrationAdvantage);
        Assert.False(stats.PowerAttack(sword));
        Assert.True(stats.PowerAttack(new HomebrewEquipment { Category = sword.Category, Properties = "Тяжёлое" }));
        Assert.True(stats.PowerAttack(new HomebrewEquipment { Category = "Простое дальнобойное оружие" }));
        s.Gear.Add(new() { Equipment = sword, Held = true });
        Assert.Equal(stats.Armor, new HeroStats(s).Armor);
        s.Gear.Add(new() { Equipment = sword, Held = true });
        Assert.Equal(stats.Armor + 1, new HeroStats(s).Armor);
        s.Gear[0].Held = false;
        Assert.Equal(stats.Armor, new HeroStats(s).Armor);
    }

    [Fact]
    public void Origins2014_FeatCapAndResistance()
    {
        var s = Character(("Воин", 1));
        s.Race = OriginCatalog.Books.Races.Single(r => r.Name == "Тифлинг");
        var feat = OriginCatalog.Books.Feats.Single(f => f.Name == "Устойчивый");
        s.Feats.Add(feat);
        s.Scores[5] = 18;
        s.Fields[feat.Rules!.Options(s, feat).Single().Key] = "Харизма";
        var stats = new HeroStats(s);
        Assert.True(stats.Trained("Харизма"));
        Assert.Equal(20, stats.Abilities["Харизма"]);
        int? current = s.Current;
        stats.ChangeHealth(7, true, DamageType.Fire);
        Assert.Equal(current - 3, s.Current);
        s.Feats.Clear();
        Assert.False(new HeroStats(s).Trained("Харизма"));
    }
}
