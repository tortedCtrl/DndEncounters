namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Theory]
    [InlineData(0,0)]
    [InlineData(1,1)]
    [InlineData(2,3)]
    [InlineData(4,5)]
    [InlineData(5,7)]
    [InlineData(8,10)]
    public void OldDraftKeepsItsSection(int old, int expected)
    {
        var s = new CharacterSheet { Step = old };
        Assert.Equal(expected, MainWindow.DraftStep(s));
        s.WizardVersion = 1;
        Assert.Equal(old, MainWindow.DraftStep(s));
    }

    [Fact]
    public void SoldierSkillIsFixedAndDoesNotSpendClassSelection()
    {
        var s = Character(("Волшебник",1));
        s.Background = OriginCatalog.Books.Backgrounds.Single(b => b.Name == "Солдат");
        s.Skills = ["Атлетика", "Магия", "Медицина", "Акробатика"];
        s.Expertise.Add("Атлетика");
        Training2014.Normalize(s);
        Assert.True(s.Skills.SetEquals(["Магия","Медицина"]));
        Assert.Empty(s.Expertise);
        Assert.Equal(4,new HeroStats(s).SkillBonus("Атлетика"));
        Assert.Equal(4,new HeroStats(s).SkillBonus("Магия"));
        s.Skills.Remove("Магия");
        Assert.Equal(2,new HeroStats(s).SkillBonus("Магия"));
        Assert.False(Training2014.Fits(s, ["Акробатика"]));
        Assert.Contains("Карты",Equipment2014.BackgroundItems(s.Background).SelectMany(Equipment2014.StartingOptions).Select(e => e.Name));
        var option = Assert.Single(Equipment2014.ToolChoices(s));
        s.Fields[option.Key] = "Кости";
        Assert.True(Equipment2014.CanUse(s,BookItem("Кости")));
        Assert.False(Equipment2014.CanUse(s,BookItem("Карты")));
    }

    [Fact]
    public void MulticlassSkillLimitsRespectEachSource()
    {
        var s = Character(("Волшебник",2),("Плут",1));
        Assert.True(Training2014.Fits(s, ["Анализ","Магия","История"]));
        Assert.False(Training2014.Fits(s, ["Анализ","Атлетика","Акробатика"]));
        Assert.Equal(2,Training2014.Expertise(s));
        Assert.Equal(0,Training2014.Expertise(Character(("Бард",2))));
        Assert.Equal(4,Training2014.Expertise(Character(("Бард",10))));
        Assert.False(new HeroStats(s).FixedTraining("Ловкость"));
        Assert.True(new HeroStats(s).FixedTraining("Интеллект"));
    }

    [Fact]
    public void DomainGrantsDoNotConsumePreparation()
    {
        var s = Character(("Жрец",1));
        var c = s.Classes.Single();
        c.Subclass = "Домен жизни";
        var bless = new HomebrewSpell { Name = "Благословение", Level = 1, Classes = "Жрец" };
        SpellRules2014.Sync(s,[bless]);
        SpellRules2014.Sync(s,[bless]);
        Assert.Single(s.Spells);
        Assert.True(SpellRules2014.Ready(s,bless));
        Assert.Empty(SpellRules2014.Chosen(s,c));
        Assert.True(Equipment2014.CanUse(s,BookItem("Латы")));
        c.Subclass = "Домен знаний";
        s.Fields["Знания/1"] = "История";
        SpellRules2014.Sync(s,[bless]);
        Assert.Empty(s.Spells);
        Assert.False(Equipment2014.CanUse(s,BookItem("Латы")));
        Assert.Equal(6,new HeroStats(s).SkillBonus("История"));
    }

    [Fact]
    public void SpellSelectionUsesClassLevelAndIndividualLimits()
    {
        var s = Character(("Волшебник",1),("Жрец",4));
        var c = s.Classes[0];
        Assert.True(HeroRules2014.Slots(s,false)[2] > 0);
        Assert.Empty(SpellRules2014.Eligible(s,new() { Classes = "Волшебник", Level = 2 }));
        Assert.Empty(SpellRules2014.Eligible(s,new() { Classes = "Бард", Level = 1 }));
        Assert.Equal(6,SpellRules2014.Limit(c,false));
        for (int i=0;i<3;i++)
        {
            var sp = new HomebrewSpell { Level = 1, Classes = "Волшебник" };
            SpellRules2014.Learn(s,c,sp);
            Assert.False(SpellRules2014.Ready(s,sp));
            s.Prepared.Add(sp.Id);
            Assert.True(SpellRules2014.Ready(s,sp));
            SpellRules2014.Learn(s,c,new() { Level = 0, Classes = "Волшебник" });
        }
        Assert.False(SpellRules2014.CanLearn(s,c,new() { Level = 0, Classes = "Волшебник" }));
        Assert.False(SpellRules2014.CanPrepare(s,c,new(s)));
        Assert.True(SpellRules2014.CanPrepare(s,s.Classes[1],new(s)));
        c.Dice.Add(4);
        Assert.Equal(8,SpellRules2014.Limit(c,false));
    }

    [Fact]
    public void KnownSpellReplacementRequiresLevelAndRespectsCount()
    {
        var s = Character(("Бард",1));
        var c = s.Classes[0];
        for (int i=0;i<3;i++) SpellRules2014.Learn(s,c,new() { Level = 1, Classes = "Бард" });
        var prior = new Hero { Sheet = s }.CopyForEditing().Sheet!;
        SpellRules2014.Forget(s,s.Spells[0]);
        Assert.NotNull(SpellRules2014.Validate(s, prior));
        HeroRules2014.Advance(s,c);
        Assert.Null(SpellRules2014.Validate(s, prior));
        SpellRules2014.Forget(s,s.Spells[0]);
        Assert.NotNull(SpellRules2014.Validate(s, prior));
    }

    [Fact]
    public void FlexibleCastingTemporarySlotAndRestReport()
    {
        var s = Character(("Чародей",4));
        int initial = HeroRules2014.Slots(s,false)[1];
        SpellRules2014.Convert(s,2,true);
        Assert.Equal(3,s.Used[SpellRules2014.Points]);
        Assert.Equal(initial+1,HeroRules2014.Slots(s,false)[1]);
        Assert.Throws<ArgumentException>(() => SpellRules2014.Convert(s,1,true));
        SpellRules2014.Convert(s,1,false);
        Assert.Equal(2,s.Used[SpellRules2014.Points]);
        Assert.Equal(1,s.UsedSlots[0]);
        HeroRules2014.Rest(s,false);
        var prior = new Hero { Sheet = s }.CopyForEditing().Sheet!;
        Assert.Equal(1,prior.CreatedSlots[1]);
        HeroRules2014.Rest(s,true);
        Assert.Equal(initial,HeroRules2014.Slots(s,false)[1]);
        var log = HeroRules2014.RestChanges(prior,s).ToArray();
        Assert.Contains(log,t => t.Contains("Единицы чародейства"));
        Assert.Contains(log,t => t.Contains("Ячейки 1"));
        Assert.Contains(log,t => t.Contains("Исчезли"));
    }

    [Fact]
    public void ExpandedPatronSpellsAreChoicesAndDoNotAutoPrepare()
    {
        var s = Character(("Колдун",1));
        var c = s.Classes.Single();
        c.Subclass = "Архифея";
        var sleep = new HomebrewSpell { Name = "Усыпление", Level = 1, Classes = "Волшебник" };
        SpellRules2014.Sync(s,[sleep]);
        Assert.Empty(s.Spells);
        Assert.True(SpellRules2014.CanLearn(s,c,sleep));
        c.Subclass = "Исчадие";
        Assert.False(SpellRules2014.CanLearn(s,c,sleep));
    }

    [Theory]
    [InlineData("Плут","Мистический ловкач","Иллюзия")]
    [InlineData("Воин","Мистический рыцарь","Воплощение")]
    public void ThirdCasterHasOneOpenSchoolAtLevelThree(string name,string subclass,string school)
    {
        var s = Character((name,3));
        var c = s.Classes.Single();
        c.Subclass = subclass;
        Assert.Equal(2,SpellRules2014.Limit(c,true));
        var any = new HomebrewSpell { School = "Прорицание", Classes = "Волшебник", Level = 1 };
        Assert.True(SpellRules2014.CanLearn(s,c,any));
        SpellRules2014.Learn(s,c,any);
        Assert.False(SpellRules2014.CanLearn(s,c,new() { School = "Некромантия", Classes = "Волшебник", Level = 1 }));
        Assert.True(SpellRules2014.CanLearn(s,c,new() { School = school, Classes = "Волшебник", Level = 1 }));
    }

    [Fact]
    public void LoreBardGetsTwoAdditionalSecretsAtLevelSix()
    {
        var s = Character(("Бард",6));
        var c = s.Classes.Single();
        HomebrewSpell Other(int level) => new() { Level = level, Classes = "Волшебник" };
        Assert.False(SpellRules2014.CanLearn(s,c,Other(3)));
        c.Subclass = "Коллегия знаний";
        Assert.Equal(11, SpellRules2014.Limit(c,false));
        Assert.False(SpellRules2014.CanLearn(s,c,Other(4)));
        foreach (var rank in new[] {0,3})
        {
            var sp = Other(rank);
            Assert.True(SpellRules2014.CanLearn(s,c,sp));
            SpellRules2014.Learn(s,c,sp);
        }
        Assert.False(SpellRules2014.CanLearn(s,c,Other(1)));
        Assert.True(SpellRules2014.CanLearn(s,c,new() { Level = 1, Classes = "Бард" }));
    }

    [Fact]
    public void NaturalAndArcaneRecoveryRespectSharedSlotsAndSeparateLimits()
    {
        var s = Character(("Друид",3),("Волшебник",2));
        s.Classes[0].Subclass = "Круг земли";
        s.UsedSlots[0] = s.UsedSlots[1] = 1;
        int[] first = [1,0,0,0,0,0,0,0,0];
        int[] second = [0,1,0,0,0,0,0,0,0];
        Assert.False(HeroRules2014.Rest(s,false,first,first));
        Assert.False(HeroRules2014.Rest(s,false,second,first));
        Assert.True(HeroRules2014.Rest(s,false,first,second));
        Assert.Equal(0,s.UsedSlots.Sum());
        Assert.Equal(0,HeroRules2014.NaturalRecovery(s));
        Assert.Equal(0,HeroRules2014.Recovery(s));
        Assert.True(HeroRules2014.Rest(s,true));
        Assert.Equal(2,HeroRules2014.NaturalRecovery(s));
        Assert.Equal(1,HeroRules2014.Recovery(s));
    }
}
