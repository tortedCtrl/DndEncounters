using System.Text.Json;
using static DndEncounters.CombatHealth;

namespace DndEncounters.Tests;

public sealed class HealthTests
{
    [Theory]
    [InlineData(null, 9)]
    [InlineData(DamageType.Fire, 0)]
    [InlineData(DamageType.Cold, 4)]
    [InlineData(DamageType.Thunder, 18)]
    [InlineData(DamageType.Poison, 9)]
    public void LegacyDefensesMatchWholeNamesOnly(DamageType? type, int expected)
    {
        var monster = new Monster
        {
            DamageImmunities = "Огонь; Яд только ночью",
            Resistances = "огонь, ХОЛОД; Ядовитый газ",
            Vulnerabilities = "Холод, Звук"
        };
        var target = new EncounterMember { HitPoints = 30, Concentrating = true };
        var check = ApplyDamage(target, 9, monster, type);
        Assert.Equal(30 - expected, target.HitPoints);
        Assert.Equal(expected, check?.Damage ?? 0);
        if (expected == 0) Assert.Null(check);
    }

    [Fact]
    public void AllDamageTypesRoundTripWithoutLosingCustomConditions()
    {
        Assert.Equal(13, DamageTypes.All.Count);
        Assert.Equal(Enum.GetValues<DamageType>(), DamageTypes.All.Select(entry => entry.Type).Order());
        foreach (var (type, name) in DamageTypes.All)
        {
            Assert.Equal(type, DamageTypes.Parse(name));
            foreach (var from in Enum.GetValues<DamageModifier>())
            foreach (var to in Enum.GetValues<DamageModifier>())
            {
                var monster = new Monster { Resistances = "Яд только ночью" };
                monster.SetDamageModifier(type, from);
                var copy = ModelCloner.CopyMonster(monster);
                copy.SetDamageModifier(type, to);
                var saved = JsonSerializer.Deserialize<Monster>(JsonSerializer.Serialize(copy))!;
                Assert.Equal(from, monster.ModifierFor(type));
                Assert.Equal(to, saved.ModifierFor(type));
                Assert.Contains("Яд только ночью", saved.Resistances);
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(DamageType.Fire)]
    [InlineData(DamageType.Cold)]
    [InlineData(DamageType.Poison)]
    [InlineData(DamageType.Thunder)]
    [InlineData(DamageType.Acid)]
    public void DamageAndHealingStayWithinBounds(DamageType? type)
    {
        var monster = new Monster { DamageImmunities = "Огонь", Resistances = "Холод, Яд", Vulnerabilities = "Звук" };
        foreach (var hp in new[] { 0, 5, 50, int.MaxValue })
        foreach (var temporary in new[] { -1, 0, 20, int.MaxValue })
        foreach (var amount in new[] { 0, 1, 2, 17, 51, int.MaxValue })
        {
            var target = new EncounterMember { HitPoints = hp, MaxHitPoints = int.MaxValue, TempHitPoints = temporary };
            long damage = type switch
            {
                DamageType.Fire => 0,
                DamageType.Cold or DamageType.Poison => amount / 2,
                DamageType.Thunder => Math.Min(int.MaxValue, 2L * amount),
                _ => amount
            };
            var after = Math.Max(0, hp - Math.Max(0, damage - Math.Max(0, temporary)));
            ApplyDamage(target, amount, monster, type);
            Assert.Equal((int)after, target.HitPoints);
            Assert.Equal((int)Math.Max(0, temporary - damage), target.TempHitPoints);
            Heal(target, amount);
            Assert.Equal((int)Math.Min(int.MaxValue, after + amount), target.HitPoints);
        }
    }

    [Fact]
    public void ConcentrationUsesAdjustedDamageEvenWhenTemporaryHitPointsAbsorbIt()
    {
        var monster = new Monster
        {
            ChallengeRating = "1", Vulnerabilities = "Звук",
            Abilities = { ["Телосложение"] = 14 }, SavingThrows = ["Телосложение"]
        };
        var target = new EncounterMember { HitPoints = 15, TempHitPoints = 30, Concentrating = true };
        var check = ApplyDamage(target, 13, monster, DamageType.Thunder);
        Assert.Equal(15, target.HitPoints);
        Assert.Equal(4, target.TempHitPoints);
        Assert.Equal(26, check?.Damage);
        Assert.Equal(13, check?.Difficulty);
        Assert.Equal(4, check?.Roll?.Bonus);
        Assert.InRange(check!.Value.Roll!.Value.Die, 1, 20);
        var manual = ApplyDamage(target, 80);
        Assert.True(manual?.AtZeroHitPoints);
        Assert.Null(manual?.Roll);
        Assert.Equal(40, manual?.Difficulty);
        Heal(target, 100);
        Assert.Equal(15, target.HitPoints);
    }

    [Fact]
    public void HitDiceRespectRangeAndNegativeAmountsAreRejected()
    {
        var monster = new Monster { HitDie = "d6", HitDiceCount = 3, HitPointModifier = 4 };
        var target = new EncounterMember();
        Assert.Equal((7, 22), HitPointRange(monster));
        RollHitPoints(target, monster);
        Assert.InRange(target.HitPoints!.Value, 7, 22);
        Assert.Equal(target.MaxHitPoints, target.HitPoints);
        Assert.Throws<ArgumentOutOfRangeException>(() => Heal(target, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ApplyDamage(target, -1));
    }
}
