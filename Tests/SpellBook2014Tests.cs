namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void SpellBookValidatesAndScalesEachEntry()
    {
        Assert.Equal(524, SpellBook2014.Cards.Count);
        Assert.Equal(524, SpellBook2014.Cards.DistinctBy(x => x.Id).Count());
        foreach (var card in SpellBook2014.Cards)
        {
            Assert.True(card.ValidationError() == null, card.Name + " " + card.ValidationError());
            Assert.Equal(2014,card.Edition);
            Assert.InRange(card.Level,0,9);
            if (card.BookId != 741) Assert.NotEmpty(card.Classes);
            Assert.NotEmpty(card.SourceUrl);
            Assert.True(card.Roll != null || card.SelfCast != null || card.Growth.Count > 0 ||
                card.Measures.Count > 0,card.Name);
            card.At(card.Level,1);
            card.At(card.Level == 0 ? 0 : 9,20);
        }
    }

    [Theory]
    [InlineData("Жрец","Домен жизни",9)]
    [InlineData("Паладин","Клятва искупления",17)]
    public void FifthCircleSubclassSpellsArePrepared(string name,string subclass,int level)
    {
        var s = Character((name,level));
        s.Classes[0].Subclass = subclass;
        SpellRules2014.Sync(s, SpellBook2014.Cards);
        Assert.Equal(10,s.AutomaticSpells.Count);
        Assert.Equal(2,s.Spells.Count(sp=>sp.Level==5 && SpellRules2014.Ready(s,sp)));
    }

    [Fact]
    public void AllClassReferencesOpenFullCards()
    {
        foreach (var key in ClassCatalog.Spells.Keys)
            Assert.True(SpellBook2014.ByNumber.ContainsKey(int.Parse(key)),key);
    }

    [Theory]
    [InlineData(170)]
    [InlineData(171)]
    [InlineData(236)]
    public void GroupCastChargesOnceAndRejectsTooManyOrRepeatedTargets(int number)
    {
        var c = Character(("Жрец",12));
        var spell = SpellBook2014.ByNumber[number];
        c.Prepared.Add(spell.Id);
        var targets = Enumerable.Range(0,SpellBook2014.GroupLimit(spell))
            .Select(_=>Character(("Воин",12))).Prepend(c).ToArray();
        foreach (var target in targets) target.Current = 1;
        SpellResult Cast(CharacterSheet[] group) => SpellScaling.Cast(c,spell,spell.Level,false,group:group);
        Assert.Throws<ArgumentException>(()=>Cast(targets));
        Assert.Throws<ArgumentException>(()=>Cast([c,c]));
        Assert.Equal(0,c.UsedSlots.Sum());
        var result = Cast(targets[..^1]);
        Assert.Equal(1,c.UsedSlots.Sum());
        Assert.Equal(1,targets[^1].Current);
        Assert.All(targets[..^1],s=>Assert.Equal(1+(int)(result.RolledHealing ?? 5),s.Current));
    }

    [Fact]
    public void FixedHealingAndMultipleBeamsScaleIndependently()
    {
        var heal = SpellBook2014.ByNumber[250];
        Assert.Equal(70L,heal.At(6,11).Roll!.Roll().Total);
        Assert.Equal(100L,heal.At(9,20).Roll!.Roll().Total);
        var blast = SpellBook2014.ByNumber[168].At(0,17);
        Assert.Contains("4",blast.Metrics);
        Assert.Equal(1,blast.Roll!.Amount.DiceCount);
    }

    [Fact]
    public void MageArmorTracksDexterityAndEndsWhenArmorIsEquipped()
    {
        var s = Character(("Чародей",4));
        var mage = SpellBook2014.ByNumber[60];
        SpellScaling.Cast(s,mage,1,false);
        Assert.Equal(15,new HeroStats(s).Armor);
        s.Scores[1] = 16;
        SpellScaling.Cast(s,mage,1,false);
        Assert.Equal(16,new HeroStats(s).Armor);
        s.Fields["Доспехи"] = "Лёгкие доспехи";
        var armor = new Gear { Equipment = Equipment2014.Items.Single(x => x.Name == "Кожаный") };
        s.Gear.Add(armor);
        Loadout2014.Equip(s,armor);
        Assert.DoesNotContain(s.Active,p => p.BookId == 60);
        Assert.Throws<ArgumentException>(()=>SpellScaling.Cast(s,mage,1,false));
        Assert.Equal(2,s.UsedSlots[0]);
    }

    [Fact]
    public void AllyGetsArmorAndUpcastAidOnlyOnce()
    {
        var ally = Character(("Чародей",4));
        var mage = Character(("Чародей",7));
        SpellScaling.Cast(mage,SpellBook2014.ByNumber[60],1,false,other:true,recipient:ally);
        Assert.Equal(15,new HeroStats(ally).Armor);
        Assert.Empty(mage.Active);
        var cleric = Character(("Жрец",7));
        var aid = SpellBook2014.ByNumber[236];
        cleric.Prepared.Add(aid.Id);
        int max = new HeroStats(ally).Maximum, hp = ally.Current ?? max;
        ally.Current = hp;
        for (int i=0;i<2;i++)
            SpellScaling.Cast(cleric,aid,3,false,other:true,recipient:ally);
        Assert.Equal(max+10,new HeroStats(ally).Maximum);
        Assert.Equal(hp+10,ally.Current);
    }

    [Fact]
    public void ElementAndWoundedTargetChangeCast()
    {
        var mage = Character(("Чародей",7));
        var cast = SpellScaling.Cast(mage,SpellBook2014.ByNumber[401],1,false,condition:"Огонь");
        Assert.Equal(DamageType.Fire,cast.Roll!.DamageType);
        Assert.Contains(cast.Effects,e=>e.Parameter==SelfParameter.Resistance && e.DamageTypes.Contains(DamageType.Fire));
        var skill = MonsterRules.SkillAbilities.Keys.First(x => !new HeroStats(mage).Trained(x));
        var knowledge = SpellBook2014.ByNumber[3938];
        mage.Prepared.Add(knowledge.Id);
        SpellScaling.Cast(mage,knowledge,2,false,condition:skill);
        Assert.True(new HeroStats(mage).Trained(skill));
        Assert.Contains("150",SpellBook2014.ByNumber[3947].At(4,7).Metrics);
        var toll = SpellBook2014.ByNumber[457];
        Assert.Equal(12,toll.ForCaster(mage,0).Choose(toll,"Цель ранена").Roll!.Amount.DieSides);
    }

    [Theory]
    [InlineData("Жрец","Домен жизни",7)]
    [InlineData("Паладин","Клятва искупления",13)]
    public void SubclassGainsAllEightSpellsThroughFourthCircle(string name,string subclass,int level)
    {
        var s = Character((name,level));
        s.Classes[0].Subclass = subclass;
        SpellRules2014.Sync(s, SpellBook2014.Cards);
        Assert.Equal(8,s.AutomaticSpells.Count);
        Assert.All(s.Spells,sp=>Assert.True(SpellRules2014.Ready(s,sp)));
    }
}
