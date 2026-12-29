using static DndEncounters.SelfParameter;

namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewSpell SelfSpell(List<SelfEffect> effects, bool include = true,
        string description = "Вокруг заклинателя вспыхивает свет.", string target = "На себя") => new()
    {
        Name = "Сияние", School = "Воплощение", Range = "На себя", Duration = "1 минута",
        CastingTime = "1 действие", Target = target, Description = description,
        SelfCast = new SelfCast(include, effects)
    };

    private static SelfEffect ArmorEffect() => new()
    {
        Parameter = ArmorClass, Operation = SelfOperation.Set, Amount = new(15, "Ловкость")
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SelfEffectsSurviveRestartIndependentlyOfDescription(bool include)
    {
        var spell = SelfSpell([
            ArmorEffect(),
            new() { Parameter = TemporaryHitPoints, Amount = new(5) },
            new() { Parameter = Damage, Amount = new(1, null, 2, 6), DamageTypes = [DamageType.Fire] },
            new() { Parameter = Healing, Amount = new(3, "Мудрость") },
            new() { Parameter = MaxHitPoints, Operation = SelfOperation.Increase, Amount = new(7) },
            new() { Parameter = Ability, Choice = "Сила", Operation = SelfOperation.Decrease, Amount = new(2) },
            new() { Parameter = Size, Choice = "Большой" },
            new() { Parameter = ConditionImmunity, Conditions = ["Испуг", "Паралич"] },
            new() { Parameter = Resistance, DamageTypes = [DamageType.Fire, DamageType.Cold] },
            new() { Parameter = Vulnerability, DamageTypes = [DamageType.Acid, DamageType.Poison] },
            new() { Parameter = Immunity, DamageTypes = [DamageType.Psychic, DamageType.Thunder] }
        ], include);
        Open().LoadLibrary().SaveSpell(spell);
        var saved = Assert.Single(Open().LoadLibrary().Spells);
        Assert.Equivalent(spell, saved, strict: true);
        Assert.Empty(saved.EffectsForCast(false));
        Assert.Equal(11, saved.EffectsForCast(true).Count);
        Assert.Equal(18L, saved.EffectsForCast(true)[0].Amount!.Resolve(new Dictionary<string, int> { ["Ловкость"] = 16 }));
        var text = saved.DisplayDescription();
        Assert.Equal(text, saved.DisplayDescription());
        Assert.Equal(spell.Description, saved.Description);
        if (!include)
        {
            Assert.Equal(saved.Description, text);
            return;
        }
        Assert.StartsWith(saved.Description + "\n\nЭффекты на себя", text);
        Assert.Contains("15 + мод. Ловкости", text);
        Assert.Contains("Урон себе (Огонь) — 2к6 + 1", text);
        Assert.Contains("Сопротивление урону — Огонь, Холод", text);
        Assert.Contains("Размер — Большой", text);
        Assert.Contains("Характеристика (Сила) — уменьшить на 2", text);
    }

    [Fact]
    public void SelfCastRequiresExplicitSelectionAndMatchingTarget()
    {
        var library = Open().LoadLibrary();
        var legacy = new HomebrewSpell
        {
            Name = "Старое", Range = "На себя", Target = "На себя", School = "Вызов",
            CastingTime = "1 действие", Duration = "Мгновенно", Description = "КД = 15"
        };
        library.SaveSpell(legacy);
        var saved = Assert.Single(Open().LoadLibrary().Spells);
        Assert.Null(saved.SelfCast);
        Assert.Empty(saved.EffectsForCast(true));
        Assert.Equal(legacy.Description, saved.DisplayDescription());
        var other = SelfSpell([ArmorEffect()], target: "Союзник");
        Assert.Empty(other.EffectsForCast(true));
        Assert.Throws<ArgumentException>(() => library.SaveSpell(other));
        Assert.Single(Open().LoadLibrary().Spells);
    }

    [Fact]
    public void GeneratedDescriptionAloneIsSufficientOnlyWhenIncluded()
    {
        var library = Open().LoadLibrary();
        Assert.Throws<ArgumentException>(() => library.SaveSpell(SelfSpell([], description: "")));
        Assert.Throws<ArgumentException>(() => library.SaveSpell(SelfSpell([ArmorEffect()], false, "")));
        library.SaveSpell(SelfSpell([ArmorEffect()], description: ""));
        var saved = Assert.Single(Open().LoadLibrary().Spells);
        Assert.Empty(saved.Description);
        Assert.StartsWith("Эффекты на себя", saved.DisplayDescription());
    }

    [Fact]
    public void InvalidEffectsAreRejectedBeforeWriting()
    {
        SelfEffect[] invalid =
        [
            new() { Parameter = Resistance },
            new() { Parameter = Immunity, DamageTypes = [DamageType.Acid, DamageType.Acid] },
            new() { Parameter = Vulnerability, DamageTypes = [(DamageType)500] },
            new() { Parameter = ConditionImmunity, Conditions = ["Чужое состояние"] },
            new() { Parameter = Size, Choice = "Нет" },
            new() { Parameter = Healing, Amount = new(-5) },
            new() { Parameter = TemporaryHitPoints, Amount = new(0, null, 1, 0) },
            ArmorEffect() with { Choice = "Лишнее" },
            ArmorEffect() with { Operation = SelfOperation.None },
            ArmorEffect() with { Amount = new(15, "Неизвестно") },
            ArmorEffect() with { Parameter = (SelfParameter)999 },
            ArmorEffect() with { Parameter = Custom, Choice = " " },
            ArmorEffect() with { Conditions = null! },
            null!
        ];
        var library = Open().LoadLibrary();
        foreach (var effect in invalid)
            Assert.Throws<ArgumentException>(() => library.SaveSpell(SelfSpell([effect])));
        Assert.Empty(Open().LoadLibrary().Spells);
    }

    [Theory]
    [InlineData("2d6 + 3", 3)]
    [InlineData("2к6-2", -2)]
    [InlineData("2К6", 0)]
    public void DiceRemainSymbolicUntilSheetSuppliesRoll(string text, int constant)
    {
        var value = SelfEffects.ParseAmount(text, "Сила")!;
        Assert.Equal(new EffectAmount(constant, "Сила", 2, 6), value);
        Assert.Equal(value, SelfEffects.ParseAmount(SelfEffects.AmountText(value), "Сила"));
        var abilities = new Dictionary<string, int> { ["Сила"] = 9 };
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Resolve(abilities));
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Resolve(abilities, 13));
        Assert.Equal(6L + constant, value.Resolve(abilities, 7));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0к6")]
    [InlineData("2к1")]
    [InlineData("2к6+")]
    [InlineData("2к6 + 99999999999")]
    [InlineData("2к6 * 5")]
    public void InvalidAmountDoesNotTurnIntoZero(string text) => Assert.Null(SelfEffects.ParseAmount(text, null));

    [Fact]
    public void BrokenSelfEffectsFileIsProtectedOnLoad()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(SelfSpell([new() { Parameter = Resistance }]));
        var file = Write("homebrew_spells/Сияние.json", json);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        Assert.Empty(library.Spells);
        library.SaveSpell(SelfSpell([ArmorEffect()]));
        Assert.Equal(json, File.ReadAllText(file));
    }
}
