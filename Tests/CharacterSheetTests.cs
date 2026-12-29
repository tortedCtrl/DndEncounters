using static DndEncounters.SelfParameter;

namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static CharacterSheet Character(params (string Name, int Level)[] classes)
    {
        var sheet = new CharacterSheet { Scores = [14, 14, 14, 14, 14, 14] };
        foreach (var (name, level) in classes)
        {
            var c = new HeroClass { Name = name };
            for (int i = 0; i < level; i++) HeroRules2014.Advance(sheet, c);
        }
        sheet.Current = new HeroStats(sheet).Maximum;
        return sheet;
    }

    private static HomebrewSpell Growing(int rank = 1) => new()
    {
        Level = rank, Name = "Свет", Description = "Свет", Target = "На себя", Duration = "1 минута",
        School = "Воплощение", Range = "На себя", CastingTime = "1 действие", Concentration = true,
        Roll = new(SpellRollKind.Damage, new(1, null, 1, 6)),
        SelfCast = new(false, [new() { Parameter = TemporaryHitPoints, Amount = new(4) }]),
        Growth = rank > 0 ? [new(true, rank+1, 1, 0, 1, 0), new(true, rank+1, 2, 1, 0, 3), new(false, 5, 0, 1, 0, 1)]
            : [new(false, 5, 6, 0, 1, 0)]
    };

    [Fact]
    public void DraftDoesNotEnterEncountersAndSurvivesRestartWithLocalSpellAndRolls()
    {
        var s = Character(("Бард", 1));
        s.Step = 6;
        s.Spells.Add(Growing());
        s.Gear.Add(new() { Equipment = new() { Name = "Доспех", Category = "Лёгкий доспех",
            Effects = new(false, [new() { Parameter = ArmorClass, When = ItemTrigger.Worn,
                Amount = new(1, null, 1, 4), Operation = SelfOperation.Increase }]) }, Worn = true });
        var armor = new HeroStats(s).Armor;
        var h = new Hero { Sheet = s };
        Open().Save("hero_drafts.json", new List<Hero> { h }, h.Id);
        var reloaded = Open().LoadLibrary();
        Assert.Empty(reloaded.Heroes);
        var copy = Assert.Single(reloaded.Drafts).Sheet!;
        Assert.Equal(armor, new HeroStats(copy).Armor);
        Assert.Equal(6, copy.Step);
        Assert.Equal(3, Assert.Single(copy.Spells).At(3, 1).Roll!.Amount.DiceCount);
        var edit = h.CopyForEditing();
        edit.Sheet!.Gear[0].Worn = false;
        Assert.True(s.Gear[0].Worn);
        Assert.Equal(12, new HeroStats(edit.Sheet).Armor);
    }

    [Fact]
    public void MulticlassChecksBothSidesAndUsesCombinedLevel()
    {
        var s = Character(("Воин", 4));
        var monk = new HeroClass { Name = "Монах" };
        s.Scores = [12,12,10,14,14,14];
        Assert.False(HeroRules2014.CanAdd(s, new() { Name = "Волшебник" }, new(s)));
        s.Scores[0] = 13;
        Assert.False(HeroRules2014.CanAdd(s, monk, new(s)));
        s.Scores[1] = 13;
        HeroRules2014.Advance(s, monk);
        Assert.Equal(3, new HeroStats(s).Mastery);
        Assert.False(HeroRules2014.CanAdd(s, new() { Name = "Монах" }, new(s)));
        Assert.True(new HeroStats(s).Trained("Телосложение"));
        Assert.False(new HeroStats(s).Trained("Ловкость"));
    }

    [Fact]
    public void AllStandardClassesHaveRequirementsAndTwentyLevels()
    {
        Assert.Equal(13, ClassCatalog.Articles.Length);
        foreach (var article in ClassCatalog.Articles)
        {
            var s = Character((article.Profile.Name, 20));
            Assert.True(HeroRules2014.Meets(s.Classes[0], new HeroStats(s).Abilities));
            Assert.False(HeroRules2014.CanAdd(s, new() { Name = "Плут" }, new(s)));
            Assert.Throws<InvalidOperationException>(() => HeroRules2014.Advance(s, s.Classes[0]));
        }
        Assert.Equal(27, HeroRules2014.Cost(HeroRules2014.Standard));
        Assert.InRange(HeroRules2014.RollScore(), 3, 18);
    }

    [Fact]
    public void UpcastConsumesChosenRankOnlyAndChangesBothDiceAndEffects()
    {
        var spell = Growing();
        var s = Character(("Волшебник", 5));
        var result = SpellScaling.Cast(s, spell, 3, false);
        Assert.Equal(3, result.Roll!.Amount.DiceCount);
        Assert.Equal(8, s.Temporary);
        Assert.Equal(1, s.UsedSlots[2]);
        Assert.Equal(1, s.UsedSlots.Sum());
        Assert.Equal(1, spell.Roll!.Amount.DiceCount);
        Assert.Throws<ArgumentException>(() => SpellScaling.Cast(s, Growing(2), 1, false));
        Assert.Throws<ArgumentException>(() => SpellScaling.Cast(s, spell, 4, false));
        SpellScaling.Cast(s, spell, 3, false);
        Assert.Throws<ArgumentException>(() => SpellScaling.Cast(s, spell, 3, false));
    }

    [Theory]
    [InlineData(4,1)]
    [InlineData(5,2)]
    [InlineData(10,2)]
    [InlineData(11,3)]
    [InlineData(17,4)]
    [InlineData(20,4)]
    public void CantripUsesTotalLevelAndNoSlot(int level, int dice)
    {
        var s = Character(("Воин", level-1), ("Волшебник", 1));
        Assert.Equal(dice, SpellScaling.Cast(s, Growing(0), 0, false).Roll!.Amount.DiceCount);
        Assert.Equal(0, s.UsedSlots.Sum());
    }

    [Fact]
    public void NamedGrowthCombinesThresholdsWithoutChangingDamage()
    {
        var spell = Growing();
        spell.Growth.Add(new(true, 2, 1, 0, 0, 1, "Цели", 2));
        spell.Growth.Add(new(false, 5, 0, 0, 0, 2, "Цели", 2));
        Assert.Null(spell.ValidationError());
        var result = spell.At(3, 5);
        Assert.Contains("Цели · 6", result.Preview());
        Assert.Equal(1, result.Roll!.Amount.Constant);
    }

    [Fact]
    public void GrowthRejectsMissingTargetsAndBadThresholds()
    {
        var spell = Growing();
        Assert.Null(spell.ValidationError());
        foreach (var rule in new SpellGrowth[] { new(true, 1, 0, 0, 1, 0), new(false, 2, -1, 0, 1, 0),
            new(false, 5, 1, 0, 999, 0), new(true, 2, 0, 2, 0, 1), new(true, 2, 0, 1, 1, 0) })
        {
            spell.Growth.Clear();
            spell.Growth.Add(rule);
            Assert.NotNull(spell.ValidationError());
        }
    }

    [Fact]
    public void PactRecoversOnShortRestWithoutRegularSlotsOrSorceryPoints()
    {
        var s = Character(("Колдун", 3), ("Чародей", 3), ("Монах", 2));
        SpellScaling.Cast(s, Growing(), 2, true);
        SpellScaling.Cast(s, Growing(), 1, false);
        s.Used["Ци"] = 2;
        s.Used["Единицы чародейства"] = 2;
        s.Current = 1;
        s.Classes[0].Spent = 3;
        s.Classes[1].Spent = 3;
        Assert.True(HeroRules2014.Rest(s, false));
        Assert.Equal(0, s.UsedPact.Sum());
        Assert.Equal(1, s.UsedSlots.Sum());
        Assert.Equal(2, s.Used["Единицы чародейства"]);
        Assert.False(s.Used.ContainsKey("Ци"));
        Assert.Equal(1, s.Current);
        Assert.True(HeroRules2014.Rest(s, true));
        Assert.Equal(0, s.UsedSlots.Sum());
        Assert.Empty(s.Used);
        Assert.Equal(2, s.Classes.Sum(c => c.Spent));
        Assert.Equal(new HeroStats(s).Maximum, s.Current);
    }

    [Fact]
    public void ArcaneRecoveryIsLimitedAndOptional()
    {
        var s = Character(("Волшебник", 5));
        s.UsedSlots[2] = s.UsedSlots[0] = 1;
        Assert.False(HeroRules2014.Rest(s, false, [1,0,1,0,0,0,0,0,0]));
        Assert.True(HeroRules2014.Rest(s, false, [0,0,1,0,0,0,0,0,0]));
        Assert.False(HeroRules2014.Rest(s, false, [1,0,0,0,0,0,0,0,0]));
        Assert.Equal(1, s.UsedSlots.Sum());
        Assert.True(HeroRules2014.Rest(s, true));
        Assert.False(s.ArcaneRecoveryUsed);
    }

    [Fact]
    public void DamagePromptsPerHitWithoutDroppingConcentration()
    {
        var s = Character(("Бард", 1));
        SpellScaling.Cast(s, Growing(), 1, false);
        var stats = new HeroStats(s);
        stats.ChangeHealth(3, true);
        Assert.Equal(stats.Maximum, s.Current);
        stats.ChangeHealth(31, true);
        Assert.Equal(0, s.Current);
        Assert.True(s.Concentrating);
        Assert.Equal(new[] {10,15}, s.Checks);
        stats.EndConcentration();
        Assert.Empty(s.Checks);
        Assert.Empty(s.Active);
    }

    [Fact]
    public void OriginsAndAttunementAffectCalculatedValuesWithoutStackingOnRefresh()
    {
        var s = Character(("Плут", 1));
        s.Race = new() { Name = "Эльф", Speed = 30, Sizes = "Средний", CreatureType = "Гуманоид", Description = "Тест",
            PermanentEffects = new(false, [new() { Parameter = Ability, Choice = "Ловкость", Amount = new(2), Operation = SelfOperation.Increase }]) };
        s.Background = new() { PermanentEffects = new(false, [new() { Parameter = SkillProficiency, Choice = "Скрытность" }]) };
        var g = new Gear { Magic = new() { Name = "Кольцо", RequiresAttunement = true,
            Effects = new(false, [new() { Parameter = ArmorClass, When = ItemTrigger.Worn, Amount = new(1), Operation = SelfOperation.Increase }]) }, Worn = true };
        s.Gear.Add(g);
        Assert.Equal(13, new HeroStats(s).Armor);
        g.Attuned = true;
        Assert.Equal(14, new HeroStats(s).Armor);
        Assert.Equal(5, new HeroStats(s).SkillBonus("Скрытность"));
        Assert.Equal(14, s.Scores[1]);
    }

    [Fact]
    public void ItemCastsUseSharedChargesOnlyWhenAttuned()
    {
        var s = Character(("Бард", 1));
        var spell = Growing();
        var entry = new ChargedSpell(new(spell.Id, spell.Name, spell.Level), 2);
        var g = new Gear { Magic = new() { RequiresAttunement = true, MaxCharges = 3, Spells = [entry] }, Spells = [spell] };
        s.Gear.Add(g);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s, g, entry));
        Assert.Equal(0, g.Used);
        g.Attuned = true;
        HeroRules2014.UseItemSpell(s, g, entry);
        Assert.Equal(2, g.Used);
        Assert.Equal(4, s.Temporary);
        Assert.Equal(0, s.UsedSlots.Sum());
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s, g, entry));
    }

    [Fact]
    public void PactUpgradePreservesSpentSlots()
    {
        var s = Character(("Колдун", 2));
        SpellScaling.Cast(s, Growing(), 1, true);
        HeroRules2014.Advance(s, s.Classes.Single());
        Assert.Equal(0, s.UsedPact[0]);
        Assert.Equal(1, s.UsedPact[1]);
        Assert.Equal((true, 2, 1), Assert.Single(SpellScaling.Available(s, Growing())));
    }

    [Fact]
    public void BackgroundTrainingAndUnarmoredDefenseRespectShield()
    {
        var s = Character(("Монах", 1));
        s.Background = new() { Skills = "Анализ, Магия" };
        Assert.Equal(4, new HeroStats(s).SkillBonus("Анализ"));
        Assert.Equal(14, new HeroStats(s).Armor);
        s.Gear.Add(new() { Equipment = new() { Category = "Щит", ArmorClass = "+2" }, Held = true });
        Assert.Equal(14, new HeroStats(s).Armor);
        s.Gear.Add(new() { Equipment = new() { Category = "Щит", ArmorClass = "+2" }, Held = true });
        Assert.Equal(14, new HeroStats(s).Armor);
    }

    [Fact]
    public void ActiveEffectsPersistWithSeparateEncounterAndDamagedDraftIsSkipped()
    {
        var s = Character(("Воин", 1));
        var h = new Hero { Sheet = s, Name = "Свет" };
        new HeroStats(s).Sync(h);
        var member = EncounterMember.FromHero(h);
        new HeroStats(s).Activate(Guid.NewGuid(), "Щит", true,
            [new() { Parameter = ArmorClass, Operation = SelfOperation.Increase, Amount = new(-5, null, 1, 4) }]);
        new HeroStats(s).ChangeHealth(3, true);
        var path = Write("hero_drafts/bad.json", """{"Sheet":{"Scores":[]}}""");
        Open().Save("heroes.json", new List<Hero> { h }, h.Id);
        var lib = Open().LoadLibrary();
        Assert.Empty(lib.Drafts);
        Assert.True(File.Exists(path));
        var copy = Assert.Single(lib.Heroes).Sheet!;
        Assert.Single(copy.Checks);
        Assert.True(copy.Concentrating);
        Assert.Equal(member.HitPoints - 3, copy.Current);
        Assert.Equal(12, new HeroStats(copy).Armor);
    }

    [Fact]
    public void MulticlassSlotsSeparatePactAndRoundArtificerUp()
    {
        var s = Character(("Изобретатель", 3), ("Следопыт", 3), ("Волшебник", 3), ("Колдун", 3));
        Assert.Equal(ClassRules2014.Slots(ClassMagic.Full, 6), HeroRules2014.Slots(s, false));
        Assert.Equal(ClassRules2014.Slots(ClassMagic.Pact, 3), HeroRules2014.Slots(s, true));
    }
}
