namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static (CharacterSheet Sheet,Gear Gear) Artifact(int index)
    {
        var s = Character(("Воин",5));
        var m = ArtifactExamples.Create()[index];
        var g = new Gear { Magic=m, Worn=true, Used=m.ChargeLifetimeSeconds>0 ? m.MaxCharges!.Value : 0 };
        s.Gear.Add(g);
        Assert.True(s.Valid(),m.ValidationError());
        return (s,g);
    }

    [Fact]
    public void ArtifactExamplesKeepTablesAfterReload()
    {
        var library = Open().LoadLibrary();
        var items = ArtifactExamples.Create();
        foreach (var m in items) library.SaveMagicItem(m);
        var saved = Open().LoadLibrary();
        Assert.Empty(saved.Store.LoadWarnings);
        foreach (var m in items) Assert.Equivalent(m,saved.MagicItems.Single(i=>i.Id==m.Id),strict:true);
    }

    [Theory]
    [InlineData(SelfOperation.Increase,1)]
    [InlineData(SelfOperation.Decrease,-1)]
    public void HitModifiersAndDamageDiceAreIndependent(SelfOperation operation,int delta)
    {
        var (s,g) = Artifact(1);
        var weapon = new Gear { Equipment=BookItem("Кинжал"), Held=true };
        s.Gear.Add(weapon);
        var before = Loadout2014.Attack(s,weapon);
        var spell = SpellBook2014.Cards.First(x=>x.Roll?.Kind==SpellRollKind.Damage);
        var original = spell.ForCaster(s,spell.Level).Roll!;
        var p = g.Magic!.Powers.Single();
        var rows = p.Rows;
        rows[4] = rows[4] with { Target="", Effects=[rows[4].Effects.Single(),
            rows[6].Effects.Single() with { Operation=operation }] };
        ArtifactRules.Use(s,g,p,new(),die:_=>5);
        var strike = Loadout2014.Attack(s,weapon);
        Assert.Equal(before.Bonus+delta,strike.Bonus);
        Assert.Equal(4+delta,new HeroStats(s).Value(SelfParameter.SpellAttack,4));
        Assert.Equal(2,strike.Damage!.Amount.DiceCount);
        Assert.Equal(before.Damage!.Amount.DieSides,strike.Damage.Amount.DieSides);
        Assert.Equal(original,spell.ForCaster(s,spell.Level).Roll);
        rows[9] = rows[9] with { Target="" };
        ArtifactRules.Use(s,g,p,new(),die:_=>10);
        Assert.Equal(before,Loadout2014.Attack(s,weapon));
        Assert.Equal(original.Amount.DiceCount+1,spell.ForCaster(s,spell.Level).Roll!.Amount.DiceCount);
        var heal = SpellBook2014.Cards.First(x=>x.Roll?.Kind==SpellRollKind.Healing);
        Assert.Equal(heal.At(heal.Level,s.Level).Roll!.Amount.DiceCount,heal.ForCaster(s,heal.Level).Roll!.Amount.DiceCount);
    }

    [Fact]
    public void SpellOnlyOutcomeUsesOneChargeAndRespectsExternalTarget()
    {
        var (s,g) = Artifact(2);
        var p = g.Magic!.Powers[0];
        var row = p.Rows[3];
        Assert.Equal("Доспех Агатиса",row.Spell!.Name);
        p.Rows[3] = row with { Target="Союзник" };
        Assert.Null(g.Magic.ValidationError());
        Assert.Contains(row.Spell.Name,ArtifactRules.Use(s,g,p,new(),die:_=>4));
        Assert.Equal(0,s.Temporary);
        Assert.Equal(1,g.Used);
        Assert.All(s.UsedSlots,x=>Assert.Equal(0,x));
    }

    [Fact]
    public void OlderArtifactModesLoadAsOrdinaryDice()
    {
        var json = """{"Name":"Реакция","Mode":"Parity","Rows":[{"Through":1,"Text":"А","Effects":[]},{"Through":2,"Text":"Б","Effects":[]}]}""";
        var power = System.Text.Json.JsonSerializer.Deserialize<ArtifactPower>(json)!;
        Assert.Equal(ArtifactMode.Dice,power.Mode);
        Assert.Equal("Реакция · к2",ArtifactRules.Caption(power));
        Assert.DoesNotContain("Parity",System.Text.Json.JsonSerializer.Serialize(power));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Цель")]
    public void ConditionRecipientsCanDifferFromRow(string target)
    {
        var (sheet,gear) = Artifact(1);
        var power = gear.Magic!.Powers.Single();
        power.Rows[0] = new(1,"",[
            new() { Parameter=SelfParameter.GainCondition, Conditions=["Отравление"], OnTarget=false },
            new() { Parameter=SelfParameter.GainCondition, Conditions=["Ошеломление","Сбит с ног"], OnTarget=true },
            new() { Parameter=SelfParameter.GainCondition, Conditions=["Глухота"] }
        ],target);
        Assert.Null(gear.Magic.ValidationError());
        var report = ArtifactRules.Use(sheet,gear,power,new(),die:_=>1);
        Assert.Contains("Отравление",sheet.Conditions);
        Assert.DoesNotContain("Ошеломление",sheet.Conditions);
        Assert.DoesNotContain("Сбит с ног",sheet.Conditions);
        Assert.Equal(target=="",sheet.Conditions.Contains("Глухота"));
        Assert.Contains("Ошеломление, Сбит с ног",report);
    }

    [Fact]
    public void RingRequiresWearingAndOnlyOverridesFirstRound()
    {
        var (s,g) = Artifact(0);
        var power = g.Magic!.Powers.Single();
        var stats = new HeroStats(s);
        Assert.True(stats.AdvantageOnSave("Ловкость",true));
        Assert.False(stats.AdvantageOnSave("Сила",true));
        Assert.False(stats.AdvantageOnSave("Ловкость"));
        Assert.Equal(ArtifactMode.LegendaryCheck,power.Mode);
        ArtifactRules.Use(s,g,power,new());
        Assert.False(ArtifactRules.Available(s,g,power,new()));
        var h = new Hero { Sheet=s };
        var first = EncounterMember.FromHero(h);
        var enemy = new EncounterMember { Initiative=40 };
        var combat = new CombatState { Heroes=[first], Monsters=[enemy] };
        CombatRules.CaptureParticipants(combat,[h],[]);
        g.Worn=false;
        ArtifactRules.Gain(g);
        Assert.False(ArtifactRules.Available(s,g,power,new()));
        Assert.False(new HeroStats(s).AdvantageOnSave("Ловкость",true));
        Assert.Same(first,CombatRules.Combatants(combat)[0]);
        CombatRules.AdvanceTurn(combat);
        CombatRules.AdvanceTurn(combat);
        Assert.Same(enemy,CombatRules.Combatants(combat)[0]);
    }

    [Fact]
    public void PendantUsesSecondaryDieAndLocksOnRepeat()
    {
        var (s,g) = Artifact(1);
        var power = g.Magic!.Powers.Single();
        Assert.Contains("Огонь",ArtifactRules.Use(s,g,power,new(),die:n=>n==10 ? 6 : 3));
        Assert.Contains("Повтор",ArtifactRules.Use(s,g,power,new(),die:_=>6));
        Assert.Throws<ArgumentException>(()=>ArtifactRules.Use(s,g,power,new()));
        ArtifactRules.End(s,g,power.Id);
        int armor = new HeroStats(s).Armor;
        ArtifactRules.Use(s,g,power,new(),die:_=>8);
        Assert.Equal(armor,new HeroStats(s).Armor);
    }

    [Fact]
    public void StatueSharesChargeAcrossModesAndExpiresOnRound()
    {
        var (s,g) = Artifact(2);
        var powers = g.Magic!.Powers;
        int armor = new HeroStats(s).Armor;
        ArtifactRules.Use(s,g,powers[1],new(),die:_=>1);
        Assert.Equal(armor+5,new HeroStats(s).Armor);
        Assert.Throws<ArgumentException>(()=>ArtifactRules.Use(s,g,powers[0],new()));
        ArtifactRules.Advance(s,g,6,true);
        Assert.Equal(armor,new HeroStats(s).Armor);
        ArtifactRules.Gain(g);
        ArtifactRules.Use(s,g,powers[0],new(),die:_=>4);
        Assert.Equal(20,s.Temporary);
        ArtifactRules.Gain(g);
        ArtifactRules.Use(s,g,powers[0],new(),die:_=>3);
        Assert.Equal(13,Assert.Single(s.Active).Effects.Single().DamageTypes.Length);
        Assert.Equal(3,g.ArtifactResults[powers[0].Id].Rounds);
        ArtifactRules.Gain(g);
        var report = ArtifactRules.Use(s,g,powers[0],new(),die:_=>2);
        Assert.Contains("Ближайший союзник",report);
        Assert.DoesNotContain("Лечение —",report);
    }

    [Fact]
    public void EndingActiveEffectClearsItsArtifactTimer()
    {
        var (s,g) = Artifact(2);
        ArtifactRules.Use(s,g,g.Magic!.Powers[1],new(),die:_=>1);
        ArtifactRules.EndEffect(s,Assert.Single(s.Active).Id);
        Assert.Empty(g.ArtifactResults);
        Assert.Empty(s.Active);
        Assert.Equal(1,g.Used);
    }

    [Fact]
    public void RemovingEquipmentStopsItsBonuses()
    {
        var (s,g) = Artifact(2);
        var p = g.Magic!.Powers[1] with { Equipped=true };
        g.Magic.Powers[1]=p;
        int armor = new HeroStats(s).Armor;
        ArtifactRules.Use(s,g,p,new(),die:_=>1);
        Assert.Equal(armor+5,new HeroStats(s).Armor);
        g.Worn=false;
        Assert.Equal(armor,new HeroStats(s).Armor);
        ArtifactRules.RemoveGear(s,g);
        Assert.Empty(s.Active);
    }

    [Fact]
    public void ShieldTimersPersistAndExpireIndividually()
    {
        var (s,g) = Artifact(3);
        Assert.False(ArtifactRules.Available(s,g,g.Magic!.Powers.Single(),new()));
        ArtifactRules.Gain(g);
        ArtifactRules.Advance(s,g,6,true);
        ArtifactRules.Gain(g);
        var h = new Hero { Sheet=s };
        Open().Save("hero_drafts.json",new List<Hero>{h},h.Id);
        var copy = Assert.Single(Open().LoadLibrary().Drafts).Sheet!;
        var shield = Assert.Single(copy.Gear);
        Assert.Equal([12,18],shield.ChargeSeconds);
        ArtifactRules.Advance(copy,shield,12,false);
        Assert.Equal([6],shield.ChargeSeconds);
        Assert.Equal(7,shield.Used);
        Assert.Equal([12,18],g.ChargeSeconds);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ShieldUsesAllChargesWithoutDamagingOwner(int n)
    {
        var (s,g) = Artifact(3);
        int? hp=s.Current;
        for(int i=0;i<n;i++) ArtifactRules.Gain(g);
        string text=ArtifactRules.Use(s,g,g.Magic!.Powers.Single(),new(),die:x=>x);
        Assert.Contains($"СЛ {10+n}",text);
        Assert.Contains($"{n}к6 → {6*n}",text);
        Assert.Contains($"Урон при успехе · {3*n}",text);
        Assert.Equal(hp,s.Current);
        Assert.Empty(g.ChargeSeconds);
        Assert.Equal(8,g.Used);
    }

    [Fact]
    public void RangesAndInvalidTables()
    {
        var (s,g) = Artifact(1);
        var p = g.Magic!.Powers[0] with { Rows=[new(3,"А",[]),new(6,"Б",[])] };
        g.Magic.Powers=[p];
        Assert.Null(g.Magic.ValidationError());
        ArtifactRules.Use(s,g,p,new(),die:_=>3);
        Assert.Equal(0,g.ArtifactResults[p.Id].Index);
        ArtifactRules.Use(s,g,p,new(),die:_=>4);
        Assert.Equal(1,g.ArtifactResults[p.Id].Index);
        p.Rows.Add(new(6,"В",[]));
        Assert.NotNull(g.Magic.ValidationError());
        p.Rows.Clear();
        Assert.NotNull(g.Magic.ValidationError());
        g.Magic.Powers=[null!];
        Assert.NotNull(g.Magic.ValidationError());
    }
}
