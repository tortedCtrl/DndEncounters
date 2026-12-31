namespace DndEncounters.Tests;

public class Bestiary2014Tests
{
    [Fact]
    public void EverySourceAndSpellReferenceLoads()
    {
        var cards = Bestiary2014.Cards;
        Assert.Equal(3139,cards.Count);
        Assert.Equal(2875,cards.DistinctBy(x=>x.SourceUrl).Count());
        Assert.Equal(cards.Count,cards.DistinctBy(x=>x.Id).Count());
        var spells = SpellBook2014.Cards.ToDictionary(s=>s.Id);
        foreach (var m in cards)
        {
            Assert.Equal(2014,m.Edition);
            Assert.NotEmpty(m.Name);
            Assert.NotEmpty(m.Source);
            Assert.NotEmpty(MonsterTextBuilder.MonsterDetails(m));
            if (m.Spellcasting is not {} caster) continue;
            Assert.True(caster.ValidationError()==null,m.Name + " " + caster.ValidationError());
            foreach (var s in caster.Spells)
            {
                Assert.Equal(s.Name,spells[s.Id].Name);
                Assert.Equal(s.Level,spells[s.Id].Level);
            }
        }
    }

    [Theory]
    [InlineData("Лич",20,12,26)]
    [InlineData("Архимаг",17,9,27)]
    public void SpellcastersRetainTheirOwnRules(string name,int dc,int attack,int count)
    {
        var m = Bestiary2014.Cards.Single(x=>x.Name==name);
        var caster = m.Spellcasting!;
        Assert.Equal(18,caster.Level);
        Assert.Equal("Интеллект",caster.Ability);
        Assert.Equal(dc,caster.SaveDc);
        Assert.Equal(attack,caster.AttackBonus);
        Assert.Equal(9,caster.Slots.Count);
        Assert.Equal(1,caster.Slots[9]);
        Assert.Equal(count,caster.Spells.Count);
        if (name=="Лич") Assert.Contains("Магия +19",MonsterTextBuilder.MonsterDetails(m));
        else Assert.Equal(2,caster.Spells.Count(s=>s.Usage=="Неограниченно"));
        var copy = ModelCloner.CloneMonster(m);
        copy.Spellcasting!.Spells.Clear();
        copy.PrintedBonuses.Clear();
        Assert.NotEmpty(m.PrintedBonuses);
        Assert.Equal(count,caster.Spells.Count);
    }
}
