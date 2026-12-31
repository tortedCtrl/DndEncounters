using System.Text.Json;

namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static EncounterMember ConditionMonster(string immunity = "") => new()
    {
        MonsterId = Guid.NewGuid(), Snapshot = new(new Monster
        {
            ConditionImmunities = immunity, Abilities = new() { ["Сила"] = 14 }, SavingThrows = ["Сила"]
        },null)
    };

    [Theory]
    [InlineData("отравление","Отравление")]
    [InlineData("опутанность","Опутан")]
    [InlineData("бессознательность","Без сознания")]
    [InlineData("сбивание с ног","Сбит с ног")]
    public void MonsterImmuneToManualAndSpellCondition(string immunity,string name)
    {
        var m = ConditionMonster("глухота, " + immunity);
        Assert.Contains("иммунитет",CombatConditions.Apply(m,name,false,new("Сила",10)));
        var effect = new SelfEffect { Parameter=SelfParameter.GainCondition,Conditions=[name,"Испуг"] };
        Assert.Equal(2,CombatConditions.ApplyEffects(m,[effect]).Count());
        Assert.Equal("Испуг",Assert.Single(m.Conditions));
        Assert.Empty(m.ConditionEnds);
    }

    [Fact]
    public void HeroImmunityAppliesToItemsAndManualEffects()
    {
        var s = Character(("Воин",3));
        var m = new EncounterMember { BattleHero = new Hero { Sheet=s } };
        var stats = new HeroStats(s);
        stats.Activate(Guid.NewGuid(),"Защита",false,[new SelfEffect { Parameter=SelfParameter.ConditionImmunity,Conditions=["Испуг"] }]);
        CombatConditions.Apply(m,"Испуг",false);
        stats.Activate(Guid.NewGuid(),"Предмет",false,[new SelfEffect
        {
            Parameter=SelfParameter.GainCondition,Conditions=["Испуг","Глухота"],
            ConditionEnds=new() { ["Испуг"]=new("Сила",16), ["Глухота"]=new(Turns:1) }
        }]);
        Assert.Equal("Глухота",Assert.Single(s.Conditions));
        Assert.Single(s.ConditionEnds);
        CombatConditions.StartTurn(m,new());
        Assert.Empty(s.Conditions);
        Assert.Empty(s.ConditionEnds);
    }

    [Fact]
    public void SavesAndDurationsSurviveReloadAndUseIndependentSettings()
    {
        var m = ConditionMonster();
        CombatConditions.Apply(m,"Испуг",false,new("Сила",14));
        CombatConditions.Apply(m,"Ослепление",false,new(Turns:2));
        CombatConditions.Apply(m,"Глухота",false);
        m = JsonSerializer.Deserialize<EncounterMember>(JsonSerializer.Serialize(m))!;
        CombatConditions.StartTurn(m,new(MonsterConditionSaves:false),()=>throw new Exception());
        Assert.Equal(3,m.Conditions.Count);
        CombatConditions.StartTurn(m,new(HeroConditionSaves:false),()=>1);
        Assert.DoesNotContain("Ослепление",m.Conditions);
        Assert.Contains("Испуг",m.Conditions);
        CombatConditions.StartTurn(m,new(HeroConditionSaves:false),()=>10);
        Assert.Equal("Глухота",Assert.Single(m.Conditions));
        Assert.Empty(m.ConditionEnds);
    }

    [Fact]
    public void HeroChecksRespectToggleAndRemoveOnlyMatchingEffect()
    {
        var s = Character(("Воин",3));
        var m = new EncounterMember { BattleHero = new Hero { Sheet=s } };
        CombatConditions.Apply(m,"Испуг",false,new("Сила",10));
        CombatConditions.Apply(m,"Глухота",false,new("Сила",40));
        CombatConditions.StartTurn(m,new(HeroConditionSaves:false),()=>throw new Exception());
        Assert.Equal(2,s.Conditions.Count);
        CombatConditions.StartTurn(m,new(MonsterConditionSaves:false),()=>20);
        Assert.Equal("Глухота",Assert.Single(s.Conditions));
        new HeroStats(s).Activate(Guid.NewGuid(),"Снятие",false,[new SelfEffect
            { Parameter=SelfParameter.RemoveCondition,Conditions=["Глухота"] }]);
        Assert.Empty(s.Conditions);
        Assert.Empty(s.ConditionEnds);
    }

    [Fact]
    public void QuickHeroUsesOnlyAnExplicitBonus()
    {
        var m = new EncounterMember();
        CombatConditions.Apply(m,"Испуг",false,new("Мудрость",13));
        CombatConditions.StartTurn(m,new(),()=>throw new Exception());
        Assert.Contains("Испуг",m.Conditions);
        m.SaveBonuses["Мудрость"] = 3;
        CombatConditions.StartTurn(m,new(),()=>10);
        Assert.Empty(m.Conditions);
    }

    [Fact]
    public void ArtifactUsesOnlySelectedOutcomeAndTargets()
    {
        var (s,g) = Artifact(1);
        var p = g.Magic!.Powers.Single();
        p.Rows[4] = p.Rows[4] with { Target="Цель",Effects=[new SelfEffect
        {
            Parameter=SelfParameter.GainCondition,Conditions=["Испуг"],ConditionEnds=new() { ["Испуг"]=new("Сила",12) }
        }] };
        var m = ConditionMonster();
        ArtifactRules.Use(s,g,p,new(),die:_=>5,targetCondition:(effect,_) => CombatConditions.ApplyEffects(m,[effect]).ToList());
        Assert.Contains("Испуг",m.Conditions);
        Assert.Equal(12,m.ConditionEnds["Испуг"].Difficulty);
        Assert.DoesNotContain("Испуг",s.Conditions);
    }

    [Theory]
    [InlineData("Наложить · Без сознания · Мудрость СЛ 15")]
    [InlineData("Наложить · Сбит с ног · ходов 2")]
    [InlineData("Снять · Отравление")]
    public void ConditionLinkRoundTrip(string text) => Assert.Equal(text,ConditionAction.Parse(text)?.Text);
}
