namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void RolledAbilitiesKeepAllFourDiceAfterAssignmentAndCopy()
    {
        var s=Character(("Воин",1));
        s.Method=ScoreMethod.Roll;
        HeroRules2014.RollAbilities(s);
        HeroRules2014.SetBase(s,0,s.Scores[5]);
        var copy=new Hero{Sheet=s}.CopyForEditing().Sheet!;
        for(int i=0;i<6;i++)
        {
            var dice=copy.ScoreDice![i];
            Assert.Equal(4,dice.Length);
            Assert.All(dice,d=>Assert.InRange(d,1,6));
            Assert.Equal(dice.Sum()-dice.Min(),copy.Scores[i]);
        }
    }

    [Fact]
    public void ManualDeathCountersAllowCorrectionsAndRespectRiseSetting()
    {
        var s=Character(("Воин",1));
        s.Current=0;
        for(int i=0;i<4;i++) Life2014.AdjustSave(s,false,1,false);
        Assert.True(Life2014.Dead(s));
        Life2014.AdjustSave(s,false,-1,false);
        Assert.Equal(2,s.Failures);
        for(int i=0;i<3;i++) Life2014.AdjustSave(s,true,1,false);
        Assert.Equal(3,s.Successes);
        Assert.Equal(0,s.Current);
        Life2014.AdjustSave(s,true,-1,false);
        Life2014.AdjustSave(s,true,1,true);
        Assert.Equal(1,s.Current);
        Assert.Equal(0,s.Failures);
    }

    [Fact]
    public void EveryClassAndSubclassGrantsItsActualFeaturesAtTheListedLevel()
    {
        int subCount = 0, grantCount = 0;
        Assert.Equal(13,ClassCatalog.Articles.Length);
        foreach (var article in ClassCatalog.Articles)
        {
            foreach (var sub in article.Subclasses)
            {
                subCount++;
                // Сверяем также с текстом статьи. Сам список выдачи может быть неполным.
                for (int i=1;i<sub.Blocks.Length;i++)
                {
                    if (sub.Blocks[i-1].Heading == 0) continue;
                    var match = System.Text.RegularExpressions.Regex.Match(sub.Blocks[i].Text,@"^(\d+)[-–]й уровень, умение");
                    if (!match.Success) continue;
                    int at = int.Parse(match.Groups[1].Value);
                    Assert.Contains(sub.Blocks[i-1].Text,(sub.Features.GetValueOrDefault(at) ?? "").Split(" · "),StringComparer.OrdinalIgnoreCase);
                }
                var s = Character((article.Profile.Name,1));
                var c = s.Classes.Single();
                var expected = new List<(int,string)>();
                for (int level=1;level<=20;level++)
                {
                    if (level>1) HeroRules2014.Advance(s,c);
                    if (level >= article.Profile.SubclassLevels[0]) c.Subclass = sub.Name;
                    if (article.Features.TryGetValue(level,out var entries))
                        expected.AddRange(entries.Select(f => (level,f.Name)));
                    if (article.Profile.ImprovesAt(level)) expected.Add((level,article.Improvement.Name));
                    if (sub.Features.TryGetValue(level,out var features))
                    {
                        var names = features.Split(" · ");
                        grantCount += names.Length;
                        expected.AddRange(names.Select(n => (level,n)));
                    }
                    var actual = ClassAbilities2014.Known(c).ToList();
                    Assert.True(expected.SequenceEqual(actual.Select(p => (p.Level,p.Feature.Name))),$"{c.Name} {sub.Name} {level}");
                    foreach (var f in actual.Where(x => x.Level == level))
                        Assert.True(!string.IsNullOrWhiteSpace(f.Feature.Text),$"{sub.Name} {f.Feature.Name}");
                    var stats = new HeroStats(s);
                    foreach (var pool in HeroRules2014.Pools(s,stats)) Assert.True(pool.Max>0);
                    foreach (var group in Progression2014.Groups(c))
                        Assert.True(group.Options.Length>=group.Count,$"{c.Name} {level} {group.Title} · {group.Options.Length}/{group.Count}");
                    _ = SpellRules2014.Granted(s,c).ToList();
                }
            }
        }
        Assert.Equal(118,subCount);
        Assert.Equal(615,grantCount);
    }

    [Fact]
    public void LifeClericUsesSlotLevelAndMaximizesOnlyHealingDiceAtSeventeen()
    {
        var s = Character(("Жрец",16));
        var c = s.Classes.Single();
        c.Subclass = "Домен жизни";
        var heal = new HomebrewSpell
        {
            Name = "Лечение",Classes = "Жрец",Level = 2,
            Roll = new(SpellRollKind.Healing,new(2,null,2,8)),
            SelfCast = new(false,[new(){Parameter = SelfParameter.Healing, Amount = new(2,null,2,8)}]),
            Target = SelfCast.TargetName
        };
        s.Prepared.Add(heal.Id);
        Assert.False(heal.ForCaster(s,2).Roll!.Maximum);
        HeroRules2014.Advance(s,c);
        var result = heal.ForCaster(s,2);
        Assert.True(result.Roll!.Maximum);
        Assert.Equal(22,result.Roll.Roll().Total);
        Assert.Equal(23,heal.ForCaster(s,3).Roll!.Roll().Total);
        Assert.False(heal.Roll.Maximum);
        s.Current = 1;
        SpellScaling.Cast(s,heal,2,false);
        Assert.Equal(23,s.Current);
        var other = new HomebrewSpell { Level=2, Classes="Жрец",Roll=heal.Roll };
        s.Prepared.Add(other.Id);
        Assert.Equal(22,SpellScaling.Cast(s,other,2,false,other:true).RolledHealing);
        Assert.Equal(27,s.Current);
        c.Subclass = "Домен войны";
        Assert.False(heal.ForCaster(s,2).Roll!.Maximum);
    }

    [Theory]
    [InlineData("Кинжал",2,false)]
    [InlineData("Короткий меч",5,true)]
    public void PairFromOneStack(string name,int quantity,bool leftFirst)
    {
        var s = Character(("Воин",3));
        var g = new Gear { Equipment = BookItem(name), Quantity = quantity };
        s.Gear.Add(g);
        Loadout2014.Equip(s,g,leftFirst);
        Loadout2014.Equip(s,g,!leftFirst);
        var json = System.Text.Json.JsonSerializer.Serialize(s);
        s = System.Text.Json.JsonSerializer.Deserialize<CharacterSheet>(json)!;
        Loadout2014.Normalize(s);
        g = Assert.Single(s.Gear);
        Assert.True(g.Paired);
        Assert.Equal(quantity,g.Quantity);
        Assert.NotNull(Loadout2014.Block(s,new Gear { Equipment = BookItem("Щит") }));
        Assert.NotNull(Loadout2014.Block(s,new Gear { Equipment = BookItem("Кинжал") }));
        Assert.Equal(2,Loadout2014.Attack(s,g).Damage!.Amount.Constant);
        Assert.Equal(0,Loadout2014.Attack(s,g,off:true).Damage!.Amount.Constant);
        s.Fields["Умения/Воин/Боевой стиль/0"] = "Сражение двумя оружиями";
        Assert.Equal(2,Loadout2014.Attack(s,g,off:true).Damage!.Amount.Constant);
        Loadout2014.Release(g,leftFirst);
        Assert.False(g.Paired);
        Assert.Equal(!leftFirst,g.LeftHand);
        Loadout2014.Equip(s,g,leftFirst);
        g.Quantity = 1;
        Loadout2014.Normalize(s);
        Assert.False(g.Paired);
        Assert.True(g.Held);
        Assert.False(Loadout2014.Left(g));
    }

    [Fact]
    public void GearUsesBothHandsAndVersatileDiceAndStyles()
    {
        var s = Character(("Воин",3));
        Gear Gear(string name)
        {
            var g = new Gear { Equipment = BookItem(name) };
            s.Gear.Add(g);
            return g;
        }
        var longsword = Gear("Длинный меч");
        var halberd = Gear("Алебарда");
        var dagger = Gear("Кинжал");
        var shortsword = Gear("Короткий меч");
        var shield = Gear("Щит");
        var plate = Gear("Латы");
        Loadout2014.Equip(s,longsword);
        Assert.Equal(10,Loadout2014.Attack(s,longsword).Damage!.Amount.DieSides);
        Assert.NotNull(Loadout2014.Block(s,halberd));
        Loadout2014.Equip(s,shield);
        Assert.Equal(8,Loadout2014.Attack(s,longsword).Damage!.Amount.DieSides);
        Assert.Equal(14,new HeroStats(s).Armor);
        Loadout2014.Equip(s,plate);
        Assert.Equal(20,new HeroStats(s).Armor);
        Assert.Equal(20,new HeroStats(s).WalkingSpeed);
        s.Fields["Умения/Воин/Боевой стиль/0"] = "Оборона";
        Assert.Equal(21,new HeroStats(s).Armor);
        s.Fields["Умения/Воин/Боевой стиль/0"] = "Дуэлянт";
        Assert.Equal(4,Loadout2014.Attack(s,longsword).Damage!.Amount.Constant);
        Loadout2014.Remove(shield);
        Loadout2014.Remove(longsword);
        Loadout2014.Equip(s,halberd);
        Assert.NotNull(Loadout2014.Block(s,dagger,true));
        Assert.NotNull(Loadout2014.Block(s,shield));
        Loadout2014.Remove(halberd);
        Loadout2014.Equip(s,shortsword);
        Loadout2014.Equip(s,dagger,true);
        Assert.Equal(0,Loadout2014.Attack(s,dagger).Damage!.Amount.Constant);
        s.Fields["Умения/Воин/Боевой стиль/0"] = "Сражение двумя оружиями";
        Assert.Equal(2,Loadout2014.Attack(s,dagger).Damage!.Amount.Constant);
        Assert.NotNull(Loadout2014.Block(s,shield));
        Assert.NotEmpty(TextTable.Find(Equipment2014.Description(BookItem("Карты"))));
    }

    [Fact]
    public void DeathSavesStabilityAndEnduranceRespectMassiveDamage()
    {
        var s = Character(("Паладин",1));
        s.Race = OriginCatalog.Books.Races.Single(r => r.Name=="Полуорк");
        var stats = new HeroStats(s);
        s.Current=2;
        stats.ChangeHealth(2,true);
        Assert.Equal(1,s.Current);
        Assert.Equal(1,s.Used[Life2014.Endurance]);
        stats.ChangeHealth(1,true);
        Assert.True(Life2014.Dying(s));
        Life2014.Save(s,1,false);
        Assert.Equal(2,s.Failures);
        Life2014.Save(s,20,false);
        Assert.Equal(1,s.Current);
        Assert.Equal(0,s.Failures);
        stats.ChangeHealth(1,true);
        for(int i=0;i<3;i++) Life2014.Save(s,10,false);
        Assert.False(Life2014.Dying(s));
        Assert.Equal(0,s.Current);
        stats.ChangeHealth(1,true,critical:true);
        Assert.Equal(2,s.Failures);
        stats.ChangeHealth(1,true);
        Assert.True(Life2014.Dead(s));
        Assert.False(HeroRules2014.Rest(s,true));
        Life2014.Rise(s);
        HeroRules2014.Rest(s,true);
        Assert.Equal(0,s.Used.GetValueOrDefault(Life2014.Endurance));
        stats.ChangeHealth(stats.Maximum*2,true);
        Assert.True(Life2014.Dead(s));
        Life2014.Rise(s);
        s.Used[Life2014.Endurance]=1;
        stats.ChangeHealth(stats.Maximum,true);
        Assert.True(Life2014.Dying(s));
        for(int i=0;i<3;i++) Life2014.Save(s,10,true);
        Assert.Equal(1,s.Current);
    }

    [Fact]
    public void ResourcesAndRerollsUseCorrectClassLevels()
    {
        var s = Character(("Чародей",3),("Воин",2));
        s.Classes[0].Subclass="Дикая магия";
        s.Feats.Add(OriginCatalog.Books.Feats.Single(f => f.Name=="Везунчик"));
        Assert.Equal(2,Life2014.Rerolls(s,false).Count());
        s.Used["Везунчик"]=3;
        s.Used[Life2014.Chaos]=1;
        Assert.Empty(Life2014.Rerolls(s,false));
        s.Current=1;
        var wind = HeroRules2014.Pools(s,new(s)).Single(p => p.Name=="Второе дыхание");
        ClassActions2014.Use(s,wind,new());
        Assert.InRange(s.Current!.Value,4,13);
        HeroRules2014.Rest(s,false);
        Assert.Empty(Life2014.Rerolls(s,false));
        Assert.Equal(0,s.Used.GetValueOrDefault(wind.Name));
        HeroRules2014.Rest(s,true);
        Assert.Equal(2,Life2014.Rerolls(s,false).Count());
    }

    [Fact]
    public void MetamagicChargesOnlyAfterValidationAndUsesFinalDamageType()
    {
        var s = Character(("Чародей",6));
        var c = s.Classes.Single();
        c.Subclass = "Наследие драконьей крови";
        s.Fields["Умения/Чародей/Драконий предок/0"] = "Красный";
        var group = Progression2014.Groups(c).Single(g => g.Title=="Метамагия");
        const string transmute = "Преобразованное заклинание";
        s.Fields[group.Key(c,0)] = transmute;
        s.Fields[group.Key(c,1)] = "Ускоренное заклинание";
        var spell = new HomebrewSpell { Classes="Чародей", Level=1, CastingTime="1 действие",
            Roll=new(SpellRollKind.Damage,new(1,null,1,6),DamageType.Cold) };
        Assert.Equal(2,Metamagic2014.Choices(s).Count());
        Assert.Throws<ArgumentException>(() => SpellScaling.Cast(s,spell,1,false,metamagic:transmute,element:DamageType.Cold));
        Assert.Empty(s.Used);
        Assert.Equal(0,s.UsedSlots[0]);
        var cast = SpellScaling.Cast(s,spell,2,false,metamagic:transmute,element:DamageType.Fire);
        Assert.Equal(3,cast.Roll!.Amount.Constant);
        Assert.Equal(DamageType.Fire,cast.Roll.DamageType);
        Assert.Equal(DamageType.Cold,spell.Roll.DamageType);
        Assert.Equal(1,s.Used[SpellRules2014.Points]);
        Assert.Equal(1,s.UsedSlots[1]);
        s.Used[SpellRules2014.Points]=5;
        Assert.Throws<ArgumentException>(() => SpellScaling.Cast(s,spell,1,false,metamagic:"Ускоренное заклинание"));
        Assert.Equal(5,s.Used[SpellRules2014.Points]);
        Assert.Equal(0,s.UsedSlots[0]);
    }

    [Fact]
    public void HealingOnSheetReportsTheSameRollThatWasApplied()
    {
        var s = Character(("Жрец",9));
        var heal = new HomebrewSpell { Level=1, Classes="Жрец", Target=SelfCast.TargetName,
            Roll=new(SpellRollKind.Healing,new(1,null,1,8)),
            SelfCast=new(false,[new(){Parameter=SelfParameter.Healing, Amount=new(1,null,1,8)}]) };
        s.Prepared.Add(heal.Id);
        s.Current=1;
        var result=SpellScaling.Cast(s,heal,1,false);
        Assert.Equal((long)s.Current!.Value-1,result.RolledHealing);
    }

    [Theory]
    [InlineData("Воин","Самурай",10,"Боевой дух",1)]
    [InlineData("Воин","Мистический лучник",15,"Магический выстрел",1)]
    [InlineData("Воин","Мастер боевых искусств",15,"Боевое превосходство",1)]
    [InlineData("Бард","",20,"Вдохновение барда",1)]
    [InlineData("Монах","",20,"Ци",4)]
    public void InitiativeRestoresOnlyExhaustedResources(string name,string sub,int level,string pool,int gain)
    {
        var s = Character((name,level));
        s.Classes.Single().Subclass = sub;
        int maximum = HeroRules2014.Pools(s,new(s)).Single(p=>p.Name==pool).Max;
        s.Used[pool]=maximum-1;
        Assert.Empty(ClassAbilities2014.OnInitiative(s));
        s.Used[pool]++;
        Assert.Equal(gain,ClassAbilities2014.OnInitiative(s)[pool]);
        s.Classes.Single().Dice.RemoveAt(level-1);
        Assert.Empty(ClassAbilities2014.OnInitiative(s));
    }

    [Fact]
    public void InvocationsAndCelestialRestUseWarlockLevel()
    {
        var s=Character(("Колдун",10));
        var c=s.Classes.Single();
        c.Subclass="Небожитель";
        var group=Progression2014.Groups(c).Single(g=>g.Title=="Таинственные воззвания");
        s.Fields[group.Key(c,0)]="МУЧИТЕЛЬНЫЙ ВЗРЫВ";
        s.Fields[group.Key(c,1)]="ОБМАНЧИВОЕ ВЛИЯНИЕ";
        s.Fields[group.Key(c,2)]="ДЬЯВОЛЬСКИЙ ВЗГЛЯД";
        Assert.Equal(3,group.Chosen(s,c).Count());
        Assert.True(new HeroStats(s).Trained("Обман"));
        Assert.Equal(120,new HeroStats(s).Darkvision);
        var blast = new HomebrewSpell { Name="Мистический заряд",Roll=new(SpellRollKind.Damage,new(0,null,1,10)) };
        Assert.Equal(2,blast.ForCaster(s,0).Roll!.Amount.Constant);
        s.Temporary=20;
        HeroRules2014.Rest(s,false);
        Assert.Equal(20,s.Temporary);
        HeroRules2014.Rest(s,true);
        Assert.Equal(12,s.Temporary);
    }

    [Fact]
    public void PreserveLifeSplitsOneChannelAndRejectsOverhealBeforeSpending()
    {
        var s = Character(("Жрец",2));
        s.Classes.Single().Subclass="Домен жизни";
        s.Current=1;
        var ally=Character(("Воин",5));
        ally.Current=0;
        ally.Failures=2;
        Assert.Throws<ArgumentException>(()=>ClassActions2014.PreserveLife(s,new(){[ally]=11},new()));
        Assert.Throws<ArgumentException>(()=>ClassActions2014.PreserveLife(s,new(){[s]=ClassActions2014.LifeLimit(s)+1},new()));
        Assert.Empty(s.Used);
        ClassActions2014.PreserveLife(s,new(){[ally]=7,[s]=3},new());
        Assert.Equal(4,s.Current);
        Assert.Equal(7,ally.Current);
        Assert.Equal(0,ally.Failures);
        Assert.Equal(1,s.Used["Божественный канал"]);
        Assert.Throws<ArgumentException>(()=>ClassActions2014.PreserveLife(s,new(){[ally]=1},new()));
        Assert.Equal(7,ally.Current);
        HeroRules2014.Rest(s,false);
        ally.Failures=3;
        ally.Current=0;
        Assert.Equal(0,ClassActions2014.LifeLimit(ally));
    }

    [Fact]
    public void StylesAndWeaponRidersAreConditionalAndDoubleDiceOnly()
    {
        var s=Character(("Воин",3));
        s.Classes.Single().Subclass="Чемпион";
        const string style = "Умения/Воин/Боевой стиль/0";
        s.Fields[style]="Сражение голыми руками";
        Assert.Equal(8,Loadout2014.Unarmed(s)!.Damage!.Amount.DieSides);
        var g=new Gear{Equipment=BookItem("Кинжал")};
        s.Gear.Add(g);
        Loadout2014.Equip(s,g);
        Assert.Equal(6,Loadout2014.Unarmed(s)!.Damage!.Amount.DieSides);
        s.Fields[style]="Сражение метательным оружием";
        Assert.Null(Loadout2014.Unarmed(s));
        Assert.Equal(2,Loadout2014.Attack(s,g).Damage!.Amount.Constant);
        Assert.Equal(4,Loadout2014.Attack(s,g,thrown:true).Damage!.Amount.Constant);
        Assert.Equal(19,Loadout2014.Attack(s,g).CriticalAt);
        s.Fields[style]=Progression2014.Technique;
        var techniques=Progression2014.Groups(s.Classes[0],s).Single(g=>g.Title==Progression2014.Technique);
        Assert.NotEmpty(techniques.Options);
        var pool=HeroRules2014.Pools(s,new(s)).Single(p=>p.Name==Progression2014.Technique);
        Assert.Contains("к6",ClassActions2014.Use(s,pool,new()));
        var cleric=Character(("Жрец",14),("Плут",3));
        cleric.Classes[0].Subclass="Домен жизни";
        cleric.Gear.Add(g);
        var strike=Loadout2014.Attack(cleric,g) with {Additional=Loadout2014.OnHit(cleric,g).ToArray()};
        Assert.Equal(2,strike.Additional.Length);
        Assert.Equal(4+12+16+2,strike.Roll(false,n=>n).Total);
        Assert.Equal(8+24+32+2,strike.Roll(true,n=>n).Total);
    }

    [Fact]
    public void WardAbsorbsBeforeTemporaryHealthAndRechargesOnlyByAbjuration()
    {
        var s=Character(("Волшебник",5));
        s.Classes.Single().Subclass="Школа Ограждения";
        var spell=new HomebrewSpell{Level=1,School="Ограждение",Classes="Волшебник"};
        s.Prepared.Add(spell.Id);
        s.Temporary=2;
        SpellScaling.Cast(s,spell,1,false);
        Assert.Equal(12,s.Number(ClassAbilities2014.Ward));
        var stats=new HeroStats(s);
        s.Concentrating=true;
        stats.ChangeHealth(10,true);
        Assert.Equal(2,s.Number(ClassAbilities2014.Ward));
        Assert.Empty(s.Checks);
        stats.ChangeHealth(5,true);
        Assert.Single(s.Checks);
        Assert.Equal(stats.Maximum-1,s.Current);
        Assert.Equal(0,s.Temporary);
        SpellScaling.Cast(s,spell,2,false);
        Assert.Equal(4,s.Number(ClassAbilities2014.Ward));
        HeroRules2014.Rest(s,false);
        Assert.Equal(4,s.Number(ClassAbilities2014.Ward));
        HeroRules2014.Rest(s,true);
        Assert.False(s.Fields.ContainsKey(ClassAbilities2014.Ward));
    }

    [Fact]
    public void LunarMagicGrantsSpellsFromTheTableByPhaseAndDiscountsOnlyMatchingSchools()
    {
        var s=Character(("Чародей",6));
        var c=s.Classes.Single();
        c.Subclass="Лунное чародейство";
        s.Fields["Умения/Чародей/Метамагия/0"]="Неуловимое заклинание";
        var spell=new HomebrewSpell{Name="Щит",Level=1,Verbal=true,School="Ограждение"};
        var ray=new HomebrewSpell{Name="Луч болезни",Level=1,School="Некромантия"};
        Assert.Equal(10,SpellRules2014.Granted(s,c).Count());
        Assert.True(SpellRules2014.Automatic(s,spell));
        Assert.Null(SpellRules2014.FreeCast(s,ray));
        Assert.Contains(HeroRules2014.Pools(s,new(s)),p=>p.Name==Metamagic2014.Boons);
        SpellScaling.Cast(s,spell,1,false,metamagic:"Неуловимое заклинание",free:true,discount:true);
        Assert.Equal(1,s.Used[Metamagic2014.Boons]);
        Assert.Equal(0,s.Used.GetValueOrDefault(SpellRules2014.Points));
        Assert.Equal(0,s.UsedSlots[0]);
        Assert.Throws<ArgumentException>(()=>SpellScaling.Cast(s,spell,1,false,free:true));
        Metamagic2014.ChangePhase(s,"Новолуние",true);
        Assert.Equal(1,s.Used[SpellRules2014.Points]);
        Assert.False(Metamagic2014.Matches(s,spell));
        SpellScaling.Cast(s,ray,1,false,free:true);
        Assert.Equal(0,s.UsedSlots[0]);
        HeroRules2014.Rest(s,true);
        SpellScaling.Cast(s,ray,1,false,free:true);
    }

    [Fact]
    public void StarsAndRunesHaveSeparateFreeUses()
    {
        var s=Character(("Друид",2));
        s.Classes.Single().Subclass="Круг звёзд";
        var spell=new HomebrewSpell{Name="Направляющий снаряд",Level=1};
        for(int i=0;i<2;i++) SpellScaling.Cast(s,spell,1,false,free:true);
        Assert.Throws<ArgumentException>(()=>SpellScaling.Cast(s,spell,1,false,free:true));
        Assert.Equal(0,s.UsedSlots[0]);
        SpellScaling.Cast(s,spell,1,false);
        Assert.Equal(1,s.UsedSlots[0]);
        var fighter=Character(("Воин",15));
        var c=fighter.Classes.Single();
        c.Subclass="Рунный рыцарь";
        var group=Progression2014.Groups(c).Single(g=>g.Title=="Резчик рун");
        for (int i=0;i<group.Count;i++) fighter.Fields[group.Key(c,i)]=group.Options[i].Name;
        Assert.Equal(5,HeroRules2014.Pools(fighter,new(fighter)).Count(p=>p.Name.EndsWith(" руна")&&p.ShortRest&&p.Max==2));
    }

    [Fact]
    public void DefensesDependOnCurrentConcentrationStyleAndClass()
    {
        var wizard=Character(("Волшебник",10));
        wizard.Classes.Single().Subclass="Военная магия";
        var before=new HeroStats(wizard);
        int initialSave=before.Saving("Сила");
        wizard.Concentrating=true;
        var active=new HeroStats(wizard);
        Assert.Equal(before.Armor+2,active.Armor);
        Assert.Equal(initialSave+2,active.Saving("Сила"));
        wizard.Concentrating=false;
        wizard.Classes.Single().Subclass="Песнь клинка";
        var song=HeroRules2014.Pools(wizard,new(wizard)).Single(p=>p.Name=="Песнь клинка");
        ClassActions2014.Use(wizard,song,new());
        var dancing=new HeroStats(wizard);
        Assert.Equal(dancing.Saving("Телосложение")+2,dancing.ConcentrationBonus);
        Assert.Equal(40,dancing.WalkingSpeed);
        var s=Character(("Варвар",1),("Чародей",1));
        s.Classes[1].Subclass="Наследие драконьей крови";
        Assert.Equal(15,new HeroStats(s).Armor);
        var monk=Character(("Монах",14));
        Assert.Equal(new HeroStats(monk).Mastery,new HeroStats(monk).DeathSaveBonus);
        monk.Current=0;
        Life2014.Save(monk,6,false,new HeroStats(monk).DeathSaveBonus);
        Assert.Equal(1,monk.Successes);
    }

    [Fact]
    public void StartingBundlesResolveLibraryItemsAndOnlyReplaceTheirOwnRow()
    {
        foreach (var article in ClassCatalog.Articles)
        {
            var groups=StartingGear2014.Groups(article.Profile.Name);
            Assert.NotEmpty(groups);
            foreach(var slot in groups.SelectMany(g=>g).SelectMany(b=>b.Slots))
                Assert.True(StartingGear2014.Items(slot).Length>0,slot);
        }
        var s=Character(("Паладин",1));
        var groupsPaladin=StartingGear2014.Groups("Паладин");
        StartingGear2014.Select(s,"first",groupsPaladin[0][0]);
        StartingGear2014.Select(s,"second",groupsPaladin[1][0]);
        Assert.Contains(s.Gear,g=>g.Item.Name=="Щит");
        StartingGear2014.Select(s,"first",groupsPaladin[0][1]);
        Assert.Equal(5,Assert.Single(s.Gear).Quantity);
        int original=new HeroStats(s).Maximum;
        s.Fields["Поправка хитов"]="-3";
        Assert.Equal(original-3,new HeroStats(s).Maximum);
        s.Fields.Remove("Поправка хитов");
        Assert.Equal(original,new HeroStats(s).Maximum);
    }
}
