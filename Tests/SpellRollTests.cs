namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewSpell RollingSpell(SpellRoll roll) => new()
    {
        Name = "Вспышка", School = "Воплощение", Range = "30 футов", Duration = "Мгновенно",
        CastingTime = "1 действие", Description = "Свет", DamageOrHealing = "Особое условие", Roll = roll
    };

    [Theory]
    [InlineData(SpellRollKind.Damage, 3, DamageType.Fire, "Урон · 2к6 + 3 · Огонь")]
    [InlineData(SpellRollKind.Healing, -1, null, "Лечение · 2к6 - 1")]
    [InlineData(SpellRollKind.Damage, 0, null, "Урон · 2к6")]
    public void SpellRollRoundTrip(SpellRollKind kind, int bonus, DamageType? type, string label)
    {
        var spell = RollingSpell(new SpellRoll(kind, new EffectAmount(bonus, null, 2, 6), type));
        Open().LoadLibrary().SaveSpell(spell);
        var saved = Assert.Single(Open().LoadLibrary().Spells);
        Assert.Equal(spell.DamageOrHealing, saved.DamageOrHealing);
        Assert.Equal(spell.Roll, saved.Roll);
        Assert.Equal(label, saved.Roll!.Label());
        var (dice, total) = saved.Roll.Roll();
        Assert.Equal(2, dice.Length);
        Assert.All(dice, die => Assert.InRange(die, 1, 6));
        Assert.Equal(dice.Sum() + bonus, total);
    }

    [Fact]
    public void CharacterAndItemRollsSurviveRestartAlongsideEffectsAndCharges()
    {
        var library = Open().LoadLibrary();
        var damage = new SpellRoll(SpellRollKind.Damage, new(3, null, 2, 8), DamageType.Cold);
        var healing = new SpellRoll(SpellRollKind.Healing, new(1, null, 1, 4));
        library.SaveFeat(new HomebrewFeat
        {
            Name = "Дар", Description = "Свет", Roll = healing, SelfCast = new(false, [ArmorEffect()])
        });
        library.SaveBackground(new HomebrewBackground { Name = "Медик", Description = "Помощь", Roll = healing });
        library.SaveRace(new HomebrewRace
        {
            Name = "Дракон", CreatureType = "Дракон", Sizes = "Средний", Speed = 30,
            PermanentEffects = new(true, [ArmorEffect()]), Roll = damage
        });
        library.SaveMagicItem(new HomebrewMagicItem
        {
            Name = "Жезл", Category = "Жезл", Rarity = "Редкий", MaxCharges = 5, Roll = damage,
            Spells = [new(new(Guid.NewGuid(), "Щит", 1), 2)]
        });
        var saved = Open().LoadLibrary();
        Assert.Empty(saved.Store.LoadWarnings);
        Assert.Equal(healing, Assert.Single(saved.Feats).Roll);
        Assert.NotNull(saved.Feats[0].SelfCast);
        Assert.Equal(healing, Assert.Single(saved.Backgrounds).Roll);
        Assert.Equal(damage, Assert.Single(saved.Races).Roll);
        Assert.NotNull(saved.Races[0].PermanentEffects);
        var item = Assert.Single(saved.MagicItems);
        Assert.Equal(damage, item.Roll);
        Assert.Equal(2, Assert.Single(item.Spells).Cost);
    }

    [Fact]
    public void InvalidRollCannotReplaceCharacterOrItemCard()
    {
        var library = Open().LoadLibrary();
        var feat = new HomebrewFeat { Name = "Дар", Description = "Свет" };
        var item = Item();
        library.SaveFeat(feat);
        library.SaveMagicItem(item);
        var invalid = new SpellRoll(SpellRollKind.Damage, new(0, null, 0, 6));
        Assert.Throws<ArgumentException>(() => library.SaveFeat(new HomebrewFeat
            { Id = feat.Id, Name = feat.Name, Description = feat.Description, Roll = invalid }));
        Assert.Throws<ArgumentException>(() => library.SaveMagicItem(new HomebrewMagicItem
            { Id = item.Id, Name = item.Name, Category = item.Category, Rarity = item.Rarity, Description = item.Description, Roll = invalid }));
        var saved = Open().LoadLibrary();
        Assert.Null(Assert.Single(saved.Feats).Roll);
        Assert.Null(Assert.Single(saved.MagicItems).Roll);
    }

    [Fact]
    public void InvalidSpellRollIsRejectedBeforeSaveOrThrow()
    {
        var valid = new SpellRoll(SpellRollKind.Healing, new EffectAmount(0, null, 2, 6));
        SpellRoll[] invalid =
        [
            valid with { Amount = new(0, null, 0, 6) },
            valid with { Amount = new(0, null, int.MaxValue, 6) },
            valid with { Amount = new(0, null, 1, 7) },
            valid with { Amount = new(0, "Ловкость", 2, 6) },
            valid with { Amount = null! },
            valid with { Kind = (SpellRollKind)99 },
            valid with { DamageType = DamageType.Cold }
        ];
        var library = Open().LoadLibrary();
        foreach (var roll in invalid)
        {
            Assert.Throws<ArgumentException>(() => library.SaveSpell(RollingSpell(roll)));
            Assert.Throws<InvalidOperationException>(() => roll.Roll());
        }
        Assert.Empty(library.Spells);
    }

    [Fact]
    public void SpellDiceSupportAllSizesAndLargeModifiers()
    {
        foreach (var sides in new[] { 4, 6, 8, 10, 12, 20 })
        {
            var roll = new SpellRoll(SpellRollKind.Damage, new(int.MaxValue, null, 12, sides));
            var (dice, total) = roll.Roll();
            Assert.Equal(12, dice.Length);
            Assert.All(dice, die => Assert.InRange(die, 1, sides));
            Assert.Equal((long)int.MaxValue + dice.Sum(), total);
        }
    }
}
