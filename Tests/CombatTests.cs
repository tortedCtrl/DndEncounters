using static DndEncounters.CombatRules;

namespace DndEncounters.Tests;

public sealed class CombatTests
{
    private static EncounterMember Active(CombatState combat) => Combatants(combat)[combat.CurrentTurn];

    [Fact]
    public void EditingAddingAndRerollingKeepTheActiveParticipant()
    {
        var active = new EncounterMember { Initiative = 8 };
        var other = new EncounterMember { Initiative = 16 };
        var combat = new CombatState { Heroes = [other, active], CurrentTurn = 1, Round = 4 };

        SetInitiative(combat, active, 20);
        Assert.Same(active, Active(combat));
        var late = new EncounterMember { InitiativeBonus = 30 };
        Assert.True(AddCombatant(combat, late));
        Assert.InRange(late.Initiative, 31, 50);
        Assert.Same(active, Active(combat));
        RollInitiative(combat);
        Assert.Same(active, Active(combat));
        Assert.InRange(active.Initiative, 1, 20);
        Assert.InRange(late.Initiative, 31, 50);
        RemoveCombatant(combat, late);
        Assert.Same(active, Active(combat));
        Assert.Equal(4, combat.Round);
    }

    [Fact]
    public void RemovingActiveParticipantUsesOldOrderWithoutAdvancingRound()
    {
        var first = new EncounterMember { Initiative = 15 };
        var middle = new EncounterMember { Initiative = 10 };
        var last = new EncounterMember { Initiative = 5 };
        var combat = new CombatState { Heroes = [first, last], Monsters = [middle], CurrentTurn = 1 };
        RemoveCombatant(combat, middle);
        Assert.Same(last, Active(combat));
        RemoveCombatant(combat, last);
        Assert.Same(first, Active(combat));
        Assert.Equal(1, combat.Round);
        AdvanceTurn(combat);
        Assert.Equal(2, combat.Round);
        RemoveCombatant(combat, first);
        AdvanceTurn(combat);
        Assert.Equal((2, 0), (combat.Round, combat.CurrentTurn));
    }

    [Fact]
    public void EqualInitiativeKeepsOrderWhenResumingAndWrapsOnce()
    {
        var a = new EncounterMember { Initiative = 12 };
        var b = new EncounterMember { Initiative = 12 };
        var c = new EncounterMember { Initiative = 12 };
        var combat = new CombatState { Heroes = [a, b], Monsters = [c], CurrentTurn = 1, Round = 6 };
        Assert.False(PrepareCombat(new Encounter { Combat = combat }));
        Assert.Equal(new[] { a, b, c }, Combatants(combat));
        Assert.Same(b, Active(combat));
        AdvanceTurn(combat);
        Assert.Same(c, Active(combat));
        AdvanceTurn(combat);
        Assert.Same(a, Active(combat));
        Assert.Equal(7, combat.Round);
    }

    [Fact]
    public void EditingHeroDraftOrDamagingParticipantLeavesCardAndPreparationUnchanged()
    {
        var hero = new Hero { Name = "Mage", ImagePath = "mage.png", MaxHitPoints = 30, Level = 7 };
        var draft = hero.CopyForEditing();
        draft.Name = "Edited";
        draft.ImagePath = "";
        var scene = new Encounter { Heroes = [EncounterMember.FromHero(hero, "scene.png")] };
        Assert.True(PrepareCombat(scene));
        var combat = scene.ActiveCombat;
        CaptureParticipants(combat, [hero], []);
        var member = Assert.Single(combat.Heroes);
        CombatHealth.ApplyDamage(member, 8);
        hero.Level = 9;
        Assert.False(CaptureParticipants(combat, [hero], []));
        Assert.Equal(7, member.Snapshot!.HeroLevel);
        Assert.Equal(22, member.HitPoints);
        Assert.Equal("scene.png", member.ImagePath);
        Assert.Equal(30, scene.Heroes.Single().HitPoints);
        Assert.Equal(30, hero.MaxHitPoints);
        Assert.Equal("Mage", hero.Name);
        Assert.Equal("mage.png", hero.ImagePath);
        Assert.False(AddCombatant(combat, EncounterMember.FromHero(hero)));
        Assert.True(AddCombatant(combat, EncounterMember.FromHero(new Hero { Name = hero.Name })));
        Assert.Equal(2, combat.Heroes.Count);
    }

    [Theory]
    [InlineData(7, null, -2)]
    [InlineData(15, null, 2)]
    [InlineData(15, 0, 0)]
    [InlineData(15, 7, 7)]
    public void GroupAndLaterArrivalHaveIndependentSnapshots(int dexterity, int? custom, int expected)
    {
        var monster = new Monster
        {
            Name = "Wolf", AverageHitPoints = 14, InitiativeBonus = custom,
            Abilities = { ["Ловкость"] = dexterity }, Resistances = "Холод"
        };
        var group = EncounterMember.FromMonster(monster, "wolf.png");
        group.Count = 2;
        var scene = new Encounter { Monsters = [group] };
        PrepareCombat(scene);
        var combat = scene.ActiveCombat;
        CaptureParticipants(combat, [], [monster]);
        Assert.True(AddCombatant(combat, EncounterMember.FromMonster(monster, "wolf.png"), monster));
        Assert.Equal(3, combat.Monsters.Select(m => m.Id).Distinct().Count());
        Assert.All(combat.Monsters, m =>
        {
            Assert.Equal(1, m.Count);
            Assert.Equal(expected, m.InitiativeBonus);
            Assert.InRange(m.Initiative - expected, 1, 20);
            Assert.Equal(14, m.HitPoints);
            Assert.Equal(m.HitPoints, m.MaxHitPoints);
        });
        monster.Resistances = "";
        combat.Monsters[0].Snapshot!.Monster!.Abilities.Clear();
        var other = combat.Monsters[1].Snapshot!.Monster!;
        Assert.Equal(dexterity, other.Abilities["Ловкость"]);
        Assert.Equal(DamageModifier.Resistance, other.ModifierFor(DamageType.Cold));
        Assert.Equal(2, group.Count);
    }
}
