namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void WildMagicThresholdResetsAndTableCoversEveryRoll()
    {
        var s=Character(("Чародей",14));
        var settings=new SheetAutomation(RisingWildMagic:true);
        Assert.Null(WildMagic2014.Spend(s,settings));
        s.Classes[0].Subclass="Дикая магия";
        Assert.Null(WildMagic2014.Spend(s,settings with {WildMagic=false}));
        for(int i=1;i<=19;i++)
        {
            Assert.Equal(i,WildMagic2014.Threshold(s,settings));
            Assert.Empty(WildMagic2014.Spend(s,settings,n=>n)!.Results);
        }
        Assert.Equal(1,WildMagic2014.Threshold(s,settings with {WildMagicEpoch=Guid.NewGuid()}));
        var wave=WildMagic2014.Spend(s,settings,n=>n)!;
        Assert.Equal(20,wave.Threshold);
        Assert.Equal(2,wave.Results.Length);
        Assert.Equal(1,WildMagic2014.Threshold(s,settings));
        for(int roll=1;roll<=100;roll++)
        {
            var result=WildMagic2014.Resolve(roll,n=>n);
            Assert.NotEmpty(result.Description);
            var copy=new Hero{Sheet=s}.CopyForEditing().Sheet!;
            if(result.Action!=null) WildMagic2014.Apply(copy,result);
            Assert.True(copy.Valid(),roll.ToString());
        }
    }

    [Fact]
    public void WildMagicFireballUsesOriginalDiceAndFireResistance()
    {
        var s=Character(("Чародей",14));
        int hp=s.Current!.Value;
        WildMagic2014.Apply(s,WildMagic2014.Resolve(71,n=>1));
        var ball=WildMagic2014.Resolve(8,n=>6);
        Assert.Equal(48,ball.Amount);
        WildMagic2014.Apply(s,ball,true);
        Assert.Equal(hp-12,s.Current);
        var ac=new HeroStats(s).Armor;
        WildMagic2014.Apply(s,WildMagic2014.Resolve(51,n=>1));
        Assert.Equal(ac+2,new HeroStats(s).Armor);
    }

    [Fact]
    public void InfusionPrerequisitesUseArtificerLevelOnly()
    {
        foreach(int level in Enumerable.Range(2,19))
        {
            var s=Character(("Изобретатель",level));
            var group=Progression2014.Groups(s.Classes[0]).Single(g=>g.Title=="Инфузии изобретателя");
            Assert.Equal(level>=6,group.Options.Any(o=>o.Name=="САПОГИ ИЗВИЛИСТОГО ПУТИ"));
            Assert.Equal(level>=10,group.Options.Any(o=>o.Name=="ШЛЕМ ОСВЕДОМЛЁННОСТИ"));
            Assert.Equal(level>=14,group.Options.Any(o=>o.Name=="ДВИЖИМЫЙ МАГИЕЙ ДОСПЕХ"));
        }
    }
}
