using System.Text.Json;

namespace DndEncounters.Tests;

public class BattleActionTests
{
    [Theory]
    [InlineData("2к6+2",4,14)]
    [InlineData("2D6 - 1",1,11)]
    [InlineData("1К4-7",0,0)]
    [InlineData("42",42,42)]
    public void AmountIsRolledOnce(string input,int low,int high)
    {
        var result = DescriptionRoll.CombatAmount(input);
        Assert.NotNull(result);
        Assert.InRange(result.Value.Value,low,high);
        Assert.Equal(low != high || low == 0,result.Value.Report.Length > 0);
    }

    [Fact]
    public void InitiativeAllowsNegativeNumbers()
    {
        Assert.Equal(-4,DescriptionRoll.CombatAmount("-4",signed:true)!.Value.Value);
        Assert.InRange(DescriptionRoll.CombatAmount("1к4-6",signed:true)!.Value.Value,-5,-2);
    }

    [Theory]
    [InlineData("-4")]
    [InlineData("1001к6")]
    [InlineData("2к0")]
    [InlineData("1к6+")]
    [InlineData("1к6+2147483647")]
    public void InvalidAmountDoesNotApply(string input) => Assert.Null(DescriptionRoll.CombatAmount(input));

    [Theory]
    [InlineData("2к6+2 · Огонь",SpellRollKind.Damage,DamageType.Fire)]
    [InlineData("1к8 · Лечение",SpellRollKind.Healing,null)]
    public void MarkupPreservesEffect(string input,SpellRollKind kind,DamageType? type)
    {
        var parsed = DescriptionRoll.Parse(input)!;
        Assert.Equal(kind,parsed.Roll.Kind);
        Assert.Equal(type,parsed.Roll.DamageType);
        Assert.Equal(parsed,DescriptionRoll.Parse(parsed.Markup().Split("**")[1]));
    }

    [Fact]
    public void TeamDefaultsAndBattleCopiesSurviveSave()
    {
        var hero = new EncounterMember { BattleHero = new Hero { Sheet = new CharacterSheet() } };
        var monster = JsonSerializer.Deserialize<EncounterMember>($"{{\"MonsterId\":\"{Guid.NewGuid()}\"}}")!;
        Assert.Equal(1,hero.Team);
        Assert.Equal(2,monster.Team);
        monster.Team = 3;
        monster.UsedSlots[2] = 1;
        var copy = ModelCloner.CloneMember(hero);
        copy.BattleHero!.Sheet!.Current = 3;
        Assert.NotEqual(3,hero.BattleHero!.Sheet!.Current);
        var saved = JsonSerializer.Deserialize<EncounterMember>(JsonSerializer.Serialize(monster))!;
        Assert.Equal(3,saved.Team);
        Assert.Equal(1,saved.UsedSlots[2]);
    }

    [Fact]
    public void TargetGroupUsesCurrentTeams()
    {
        var a = new EncounterMember();
        var b = new EncounterMember { Team = 2 };
        var rule = new Targeting(TargetGroup.Enemy,TargetMode.Rays,3,AreaShape.None,"60","","","");
        Assert.True(rule.Allows(a,b));
        b.Team = 1;
        Assert.False(rule.Allows(a,b));
        Assert.True(rule.AcceptsCount(3));
        Assert.False(rule.AcceptsCount(4));
    }
}
