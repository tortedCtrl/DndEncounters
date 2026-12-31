namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void MagicLibraryLoadsWithCleanDescriptions()
    {
        Assert.Equal(934, MagicItems2014.Cards.Count);
        Assert.Equal(934, MagicItems2014.Cards.DistinctBy(m => m.Id).Count());
        Assert.Equal(MagicItems2014.Options.Count, MagicItems2014.Options.DistinctBy(m => m.Id).Count());
        foreach (var m in MagicItems2014.Cards.Concat(MagicItems2014.Options))
        {
            Assert.True(m.ValidationError() == null, m.Name + " " + m.ValidationError());
            Assert.NotEmpty(m.Rules);
            Assert.Equal(m.Description, m.DisplayDescription());
            if (m.GrantedSpell > 0) Assert.True(SpellBook2014.ByNumber.ContainsKey(m.GrantedSpell));
        }
    }

    [Fact]
    public void WandRequiresHandAndRestoresOnlySpentCharges()
    {
        var s = Character(("Волшебник",7));
        var wand = MagicItems2014.Options.Single(i => i.Number == 20);
        var entry = wand.Spells.Single();
        var spell = SpellBook2014.Cards.Single(x => x.Id == entry.Spell.Id);
        var gear = new Gear { Magic = wand, Attuned = true, Spells = [spell] };
        s.Gear.Add(gear);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,gear,entry));
        gear.Held = true;
        Assert.Contains("СЛ 15",spell.ForCaster(s,spell.Level,fixedDc:wand.ItemDc).Preview());
        HeroRules2014.UseItemSpell(s,gear,entry);
        Assert.Equal(1,gear.Used);
        Assert.Equal(1,MagicItems2014.Recover(gear));
        Assert.Equal(0,gear.Used);
    }

    [Fact]
    public void SerpentScaleAllowsFullDexterity()
    {
        var s = Character(("Воин",7));
        s.Scores[1] = 20;
        var armor = MagicItems2014.Options.Single(i => i.Number == 2119);
        s.Gear.Add(new Gear { Magic = armor, Worn = true });
        Assert.Equal(19,new HeroStats(s).Armor);
    }

    [Fact]
    public void SafeguardingUsesTotalLevelAndDawnChargeWithoutConcentration()
    {
        var s = Character(("Воин",5),("Волшебник",2));
        int hp = new HeroStats(s).Maximum;
        var armor = MagicItems2014.Options.Single(m => m.Number == 6443 && m.BaseItem == "Латы");
        var g = new Gear { Magic = armor, Worn = true };
        s.Gear.Add(g);
        Assert.Equal(hp,new HeroStats(s).Maximum);
        g.Attuned = true;
        Assert.Equal(hp+17,new HeroStats(s).Maximum);
        var entry = armor.Spells.Single();
        s.Active.Add(new(Guid.NewGuid(),"Концентрация",true,[]));
        HeroRules2014.UseItemSpell(s,g,entry);
        Assert.Contains(s.Active,a => a.BookId == 158 && !a.Concentration);
        Assert.Contains(s.Active,a => a.Concentration);
        Assert.All(s.UsedSlots,n => Assert.Equal(0,n));
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,g,entry));
        Assert.Equal(1,MagicItems2014.Recover(g));
        g.Worn = false;
        Assert.Equal(hp,new HeroStats(s).Maximum);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,g,entry));
    }

    [Fact]
    public void DirectItemSpellsResolveAndRandomResultsAreExcluded()
    {
        foreach (var m in MagicItems2014.Options)
        foreach (var entry in m.Spells)
            Assert.NotNull(MagicItems2014.Spell(new Gear { Magic=m },entry));
        Assert.Empty(MagicItems2014.Cards.Single(m => m.Number == 28).Spells);
        var s = Character(("Воин",7));
        var ring = MagicItems2014.Options.Single(m => m.Number == 104);
        var g = new Gear { Magic=ring, Worn=true, Attuned=true };
        s.Gear.Add(g);
        for (int i=0;i<2;i++) HeroRules2014.UseItemSpell(s,g,ring.Spells.Single());
        Assert.Equal(0,g.Used);
    }

    [Fact]
    public void InstrumentSpellsHaveIndependentDailyUses()
    {
        var s = Character(("Бард",7));
        var harp = MagicItems2014.Options.Single(m => m.Number == 9041);
        var g = new Gear { Magic=harp, Attuned=true };
        s.Gear.Add(g);
        var first = harp.Spells.First();
        HeroRules2014.UseItemSpell(s,g,first);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,g,first));
        HeroRules2014.UseItemSpell(s,g,harp.Spells.Last());
        Assert.Equal(2,g.SpentItemSpells.Count);
        g.SpentItemSpells.Clear();
        Assert.True(MagicItems2014.Ready(s,g,first,true));
    }

    [Fact]
    public void ExistingArmorAndAttunedAxeKeepTheirState()
    {
        var armor = MagicItems2014.Options.Single(m => m.Number == 6443 && m.BaseItem == "Латы");
        var g = new Gear { Worn=true, Attuned=true, Magic=new HomebrewMagicItem {
            Id=armor.Id, Number=6443, Edition=2014, BaseItem="Латы", Name=armor.Name
        }};
        MagicItems2014.Refresh(g);
        Assert.True(g.Worn && g.Attuned);
        Assert.Single(g.Magic!.Spells);
        var s = Character(("Воин",7));
        int hp = new HeroStats(s).Maximum;
        s.Gear.Add(g);
        Assert.Equal(hp+17,new HeroStats(s).Maximum);
        g.Worn = false;
        s.Gear.Add(new Gear { Magic=MagicItems2014.Options.First(m => m.Number == 237), Attuned=true });
        Assert.Equal(hp+7,new HeroStats(s).Maximum);
    }

    [Theory]
    [InlineData("Вода",5)]
    [InlineData("Воздух",4)]
    [InlineData("Земля",4)]
    [InlineData("Огонь",4)]
    public void RingSpellsFollowSavedPlane(string plane,int count)
    {
        var s = Character(("Воин",7));
        var ring = MagicItems2014.Options.Single(m => m.Number == 96);
        var g = new Gear { Magic=new HomebrewMagicItem { Edition=2014, Number=96 }, Worn=true, Attuned=true, Used=1 };
        MagicItems2014.Refresh(g);
        Assert.Same(ring,g.Magic);
        Assert.Equal(1,g.Used);
        g.Used = 0;
        s.Gear.Add(g);
        Assert.DoesNotContain(ring.Spells,e => MagicItems2014.Granted(g,e));
        g.RingPlane = plane;
        Assert.Single(ring.Spells,e => MagicItems2014.Granted(g,e));
        var locked = ring.Spells.First(e => e.RequiredPlane == plane);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,g,locked));
        g.RingUnlocked = true;
        var copy = System.Text.Json.JsonSerializer.Deserialize<Gear>(System.Text.Json.JsonSerializer.Serialize(g))!;
        Assert.Equal(count,ring.Spells.Count(e => MagicItems2014.Granted(copy,e)));
        HeroRules2014.UseItemSpell(s,g,locked);
        Assert.Equal(locked.Cost,g.Used);
        Assert.Throws<ArgumentException>(() => HeroRules2014.UseItemSpell(s,g,ring.Spells.First(e => e.RequiredPlane != null && e.RequiredPlane != plane)));
        var stats = new HeroStats(s);
        if (plane == "Вода") Assert.Equal(stats.WalkingSpeed,stats.Movement("Плавание"));
        if (plane == "Воздух") Assert.Equal(stats.WalkingSpeed,stats.Movement("Полёт"));
    }

    [Fact]
    public void AmuletSetsMinimumAndPotionHealsOnce()
    {
        var s = Character(("Воин",7));
        var amulet = new Gear { Magic = MagicItems2014.Options.First(i => i.Number == 4), Worn = true, Attuned = true };
        s.Gear.Add(amulet);
        Assert.Equal(19, new HeroStats(s).Abilities["Телосложение"]);
        s.Scores[2] = 20;
        Assert.Equal(20, new HeroStats(s).Abilities["Телосложение"]);
        var potion = new Gear { Magic = MagicItems2014.Options.First(i => i.Number == 61) };
        s.Gear.Add(potion);
        s.Current = 1;
        MagicItems2014.Consume(s,potion,new());
        Assert.InRange(s.Current!.Value,5,11);
        Assert.DoesNotContain(potion,s.Gear);
        Assert.Throws<ArgumentException>(() => MagicItems2014.Consume(s,potion,new()));
    }
}
