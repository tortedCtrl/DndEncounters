namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewFeat Feat(string name) => OriginCatalog.Books.Feats.Single(x => x.Name == name);

    [Fact]
    public void AutomationPersistsAcrossThemeFolderAndRestart()
    {
        var store = Open();
        var manual = new SheetAutomation(false, false, true, false, false, false, RollConcentration: true);
        store.Configure("dark", manual);
        store.Configure("light");
        var restored = new AppDataStore(Settings);
        Assert.Equal(manual, restored.Automation);
        var folder = Directory.CreateDirectory(Path.Combine(_root.FullName, "other"));
        Assert.Equal(manual, restored.OpenFolder(folder.FullName).Store.Automation);
        Assert.Equal(manual, new AppDataStore(Settings).Automation);
        File.WriteAllText(Path.Combine(Settings, "settings.json"), "{\"theme\":\"dark\"}");
        Assert.Equal(new SheetAutomation(), new AppDataStore(Settings).Automation);
    }

    [Fact]
    public void AllFeatsOfferAnActionOrReferenceWithoutSpendingOnPreview()
    {
        foreach (var feat in OriginCatalog.Books.Feats)
        {
            var s = Character(("Бард", 5));
            s.Feats.Add(feat);
            var stats = new HeroStats(s);
            var actions = FeatActions2014.Actions(feat, s, stats).ToArray();
            Assert.NotEmpty(actions);
            Assert.Empty(s.Used);
            foreach (var action in actions)
            {
                Assert.NotEmpty(action.Recharge(s, s));
                if (action.Pool != null) Assert.Contains(action.Pool, HeroRules2014.Pools(s, stats));
                if (action.Effect == FeatEffect.Reference) continue;
                if (action.Effect == FeatEffect.Stabilize) s.Current = 0;
                var result = action.Apply(feat, s, s, new(Effects: false, ItemCharges: false, FeatUses: false, SpellSlots: false));
                Assert.NotEmpty(result.Report);
                Assert.False(result.ActorChanged);
                Assert.False(result.TargetChanged);
                Assert.Empty(s.Used);
            }
        }
    }

    [Fact]
    public void HealerUsesTargetsHitDiceAndRecoveryAndSpendsOneKitCharge()
    {
        var s = Character(("Бард", 1));
        var target = Character(("Воин", 5));
        target.Current = 1;
        var feat = Feat("Лекарь");
        var actions = FeatActions2014.Actions(feat, s, new(s)).ToArray();
        Assert.Throws<ArgumentException>(() => actions[0].Apply(feat, s, target, new()));
        var kit = new Gear { Equipment = new() { Name = "Комплект целителя", Category = "Снаряжение" }, Used = 8 };
        s.Gear.Add(kit);
        Assert.Contains("1к6", actions[0].Apply(feat, s, target, new()).Report);
        Assert.InRange(target.Current!.Value, 11, 16);
        Assert.Equal(9, kit.Used);
        HeroRules2014.Rest(s, true);
        Assert.Throws<ArgumentException>(() => actions[0].Apply(feat, s, target, new()));
        Assert.Equal(9, kit.Used);
        HeroRules2014.Rest(target, false);
        target.Current = 0;
        actions[1].Apply(feat, s, target, new());
        Assert.Equal(1, target.Current);
        Assert.Equal(10, kit.Used);
        HeroRules2014.Rest(target, true);
        Assert.NotNull(actions[0].Blocked(s, target, new()));
        Assert.Equal(10, kit.Used);
    }

    [Fact]
    public void HealingAndChargesCanBeTrackedSeparately()
    {
        var s = Character(("Бард", 1));
        var target = Character(("Воин", 5));
        target.Current = 1;
        s.Gear.Add(new Gear { Equipment = new() { Name = "Набор целителя", Category = "Снаряжение" } });
        var feat = Feat("Лекарь");
        Assert.Equal(feat.Description.Split('\n'), OriginCatalog.Books.Blocks(feat).Select(x => x.Text));
        var action = FeatActions2014.Actions(feat, s, new(s)).First();
        var preview = action.Apply(feat, s, target, new(Effects: false, FeatUses: false));
        Assert.True(preview.ActorChanged);
        Assert.False(preview.TargetChanged);
        Assert.Equal(1, target.Current);
        Assert.Equal(1, s.Gear.Single().Used);
        Assert.Empty(target.Used);
        var heal = action.Apply(feat, s, target, new(ItemCharges: false));
        Assert.False(heal.ActorChanged);
        Assert.True(heal.TargetChanged);
        Assert.True(target.Current > 1);
        Assert.Equal(1, s.Gear.Single().Used);
        Assert.NotEmpty(target.Used);
    }

    [Fact]
    public void PortalRespectsBothAutomaticSuccessAndManualResolution()
    {
        var s = Character(("Воин", 5));
        s.Current = 10;
        var feat = Feat("Планарный странник");
        var portal = FeatActions2014.Actions(feat, s, new(s)).Single(a => a.Effect == FeatEffect.Portal);
        Assert.Contains("без броска", portal.Apply(feat, s, s, new(AutomaticSuccess: true)).Report);
        Assert.Contains("Сравните со СЛ", portal.Apply(feat, s, s, new(CheckResults: false)).Report);
        Assert.Equal(10, s.Current);
        var failed = (portal with { Bonus = -2 }).Apply(feat, s, s, new());
        Assert.Contains("3к8", failed.Report);
        Assert.InRange(s.Current!.Value, 0, 7);
        Assert.True(failed.ActorChanged);
    }

    [Fact]
    public void ActiveFeatsCanRunWithDefaultSettingsAndFreshResources()
    {
        foreach (var feat in OriginCatalog.Books.Feats)
        {
            var template = Character(("Бард", 5));
            template.Feats.Add(feat);
            foreach (var action in FeatActions2014.Actions(feat, template, new(template)))
            {
                if (action.Effect == FeatEffect.Reference) continue;
                var s = Character(("Бард", 5));
                s.Feats.Add(feat);
                s.Gear.Add(new Gear { Equipment = new() { Name = "Комплект целителя", Category = "Снаряжение" } });
                s.Current = action.Effect == FeatEffect.Stabilize ? 0 : 1;
                var outcome = action.Apply(feat, s, s, new());
                Assert.NotEmpty(outcome.Report);
                if (action.Pool != null) Assert.Equal(1, s.Used[action.Pool.Name]);
            }
        }
    }

    [Fact]
    public void LuckyCannotOverdrawAndOnlyRecoversAfterLongRest()
    {
        var s = Character(("Бард", 1));
        var feat = Feat("Везунчик");
        s.Feats.Add(feat);
        var action = FeatActions2014.Actions(feat, s, new(s)).Single();
        for (int i = 0; i < 3; i++) Assert.Contains("1к20", action.Apply(feat, s, s, new()).Report);
        Assert.Equal(3, s.Used[feat.Name]);
        HeroRules2014.Rest(s, false);
        Assert.Throws<ArgumentException>(() => action.Apply(feat, s, s, new()));
        HeroRules2014.Rest(s, true);
        Assert.Null(action.Blocked(s, s, new()));
    }

    [Fact]
    public void EffectsAndSlotsCanBeSwitchedIndependently()
    {
        var s = Character(("Бард", 2));
        var spell = Growing();
        SpellScaling.Cast(s, spell, 1, false, new(Effects: false));
        Assert.False(s.Concentrating);
        Assert.Equal(0, s.Temporary);
        Assert.Equal(1, s.UsedSlots[0]);
        int slots = HeroRules2014.Slots(s, false)[0];
        s.UsedSlots[0] = slots;
        SpellScaling.Cast(s, spell, 1, false, new(SpellSlots: false));
        Assert.Equal(slots, s.UsedSlots[0]);
        Assert.True(s.Concentrating);
        Assert.Equal(4, s.Temporary);
    }

    [Fact]
    public void CustomFeatReportsRollAndOnlyAppliesSelfEffectsWhenEnabled()
    {
        var s = Character(("Бард", 1));
        var feat = new HomebrewFeat { Name = "Защита", Roll = new(SpellRollKind.Damage, new(0, null, 1, 6)),
            SelfCast = new(false, [new() { Parameter = SelfParameter.TemporaryHitPoints, Amount = new(4) }]) };
        var action = FeatActions2014.Actions(feat, s, new(s)).Single();
        Assert.Contains("выпало", action.Apply(feat, s, s, new(Effects: false)).Report);
        Assert.Equal(0, s.Temporary);
        action.Apply(feat, s, s, new());
        Assert.Equal(4, s.Temporary);
    }
}
