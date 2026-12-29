using static DndEncounters.SelfParameter;

namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void LegacyCardsRemainTextOnlyAndMalformedEffectsAreProtected()
    {
        Write("homebrew_magic_items/Ключ.json",
            """{"Name":"Ключ","Category":"Другое","Rarity":"Редкий","Description":"КД +1","MaxCharges":3}""");
        Write("homebrew_feats/Путь.json", """{"Name":"Путь","Description":"Сила +1","AbilityIncrease":"+1"}""");
        Write("homebrew_backgrounds/Поэт.json", """{"Name":"Поэт","Description":"Стихи","Languages":"Два на выбор"}""");
        Write("homebrew_races/Эльф.json",
            """{"Name":"Эльф","Description":"Лесной","CreatureType":"Фея","Sizes":"Средний","Speed":30}""");
        const string broken = """{"Name":"Щит","PermanentEffects":{"IncludeInDescription":true,"Effects":null}}""";
        var path = Write("homebrew_feats/Щит.json", broken);
        var library = Open().LoadLibrary();
        Assert.Single(library.Store.LoadWarnings);
        Assert.Null(Assert.Single(library.Races).PermanentEffects);
        Assert.Null(Assert.Single(library.Backgrounds).PermanentEffects);
        var feat = Assert.Single(library.Feats);
        Assert.Null(feat.SelfCast);
        Assert.Null(feat.PermanentEffects);
        Assert.Equal("Сила +1", feat.DisplayDescription());
        var item = Assert.Single(library.MagicItems);
        Assert.Null(item.Effects);
        Assert.Empty(item.Spells);
        Assert.Equal(3, item.MaxCharges);
        library.SaveFeat(new HomebrewFeat { Name = "Щит", Description = "Защита" });
        Assert.Equal(broken, File.ReadAllText(path));
    }

    [Fact]
    public void OriginsKeepPermanentBenefitsSeparateFromFeatActivation()
    {
        var library = Open().LoadLibrary();
        var benefits = new EffectSet(true, [
            new() { Parameter = Language, Choice = "Эльфийский" },
            new() { Parameter = SkillProficiency, Choice = "Атлетика" },
            new() { Parameter = SaveProficiency, Choice = "Ловкость" },
            new() { Parameter = ToolProficiency, Choice = "Набор травника" },
            new() { Parameter = WeaponProficiency, Choice = "Лук" },
            new() { Parameter = ArmorProficiency, Choice = "Щиты" },
            new() { Parameter = Ability, Choice = "Сила", Operation = SelfOperation.Increase, Amount = new(2) }
        ]);
        library.SaveRace(new HomebrewRace
        {
            Name = "Лесные", CreatureType = "Фея", Sizes = "Средний", Speed = 30,
            Languages = "Один язык на выбор", PermanentEffects = benefits
        });
        library.SaveBackground(new HomebrewBackground
        {
            Name = "Ботаник", Description = "Сбор трав", PermanentEffects = benefits with { IncludeInDescription = false }
        });
        library.SaveFeat(new HomebrewFeat
        {
            Name = "Знахарь", PermanentEffects = benefits,
            SelfCast = new(true, [new() { Parameter = Healing, Amount = new(1, null, 2, 4) }])
        });
        var saved = Open().LoadLibrary();
        Assert.Empty(saved.Store.LoadWarnings);
        var race = Assert.Single(saved.Races);
        Assert.Equal("Один язык на выбор", race.Languages);
        Assert.Same(race, Assert.Single(MainWindow.RaceFields([race]).Apply("эльфийский", 0, false)));
        Assert.Equivalent(benefits, race.PermanentEffects, strict: true);
        Assert.Contains("Владение навыком — Атлетика", race.DisplayDescription());
        var background = Assert.Single(saved.Backgrounds);
        Assert.Equal("Сбор трав", background.DisplayDescription());
        Assert.Equal(7, background.PermanentEffects!.Effects.Count);
        var fields = MainWindow.BackgroundFields([background]);
        fields.Filters.Single(f => f.Title == "Навыки").Selected.Add("Атлетика");
        Assert.Same(background, Assert.Single(fields.Apply("травника", 0, false)));
        var feat = Assert.Single(saved.Feats);
        Assert.Empty(feat.Description);
        Assert.Equal(Healing, Assert.Single(feat.SelfCast!.Effects).Parameter);
        Assert.Equivalent(benefits, feat.PermanentEffects, strict: true);
        Assert.Contains("Постоянные эффекты", feat.DisplayDescription());
        Assert.Contains("Эффекты на себя\n• Лечение себя — 2к4 + 1", feat.DisplayDescription());
        Assert.Contains("Сила", MainWindow.FeatFields([feat]).Filters.Single(f => f.Title == "Характеристики").Options);
    }

    [Fact]
    public void IncorrectOrInstantPermanentBenefitsAreRejected()
    {
        var library = Open().LoadLibrary();
        SelfEffect[] invalid =
        [
            new() { Parameter = Language, Choice = " " },
            new() { Parameter = SkillProficiency, Choice = "Сила" },
            new() { Parameter = SaveProficiency, Choice = "Атлетика" },
            new() { Parameter = WeaponProficiency, Choice = "Меч", Amount = new(1) },
            new() { Parameter = Healing, Amount = new(1) },
            ArmorEffect() with { When = ItemTrigger.Worn }
        ];
        foreach (var effect in invalid)
            Assert.Throws<ArgumentException>(() => library.SaveBackground(new HomebrewBackground
            {
                Name = "Моряк", Description = "Текст", PermanentEffects = new(true, [effect])
            }));
        Assert.Throws<ArgumentException>(() => library.SaveFeat(new HomebrewFeat
        {
            Name = "Страж", SelfCast = new(false, [ArmorEffect()])
        }));
        Assert.Empty(Open().LoadLibrary().Backgrounds);
    }

    [Fact]
    public void ItemEffectsDependOnEquipmentAndAttunementAndDoNotTriggerActivation()
    {
        var item = new HomebrewMagicItem
        {
            Name = "Обруч", Category = "Другое", Rarity = "Редкий", RequiresAttunement = true,
            Effects = new(true, [
                ArmorEffect() with { When = ItemTrigger.Worn },
                new() { Parameter = Language, Choice = "Гномий", When = ItemTrigger.Held },
                new() { Parameter = ToolProficiency, Choice = "Флейта", When = ItemTrigger.Carried },
                new() { Parameter = SkillProficiency, Choice = "Атлетика", When = ItemTrigger.Attuned },
                new() { Parameter = Healing, Amount = new(4), When = ItemTrigger.Activated }
            ])
        };
        Open().LoadLibrary().SaveMagicItem(item);
        var saved = Assert.Single(Open().LoadLibrary().MagicItems);
        Assert.Equivalent(item, saved, strict: true);
        Assert.Empty(saved.EquippedEffects(true, true, false));
        Assert.Empty(saved.ActivationEffects(false));
        Assert.Equal([ToolProficiency, SkillProficiency], saved.EquippedEffects(false, false, true).Select(e => e.Parameter));
        Assert.Equal([ArmorClass, ToolProficiency, SkillProficiency], saved.EquippedEffects(true, false, true).Select(e => e.Parameter));
        Assert.Equal([Language, ToolProficiency, SkillProficiency], saved.EquippedEffects(false, true, true).Select(e => e.Parameter));
        Assert.Equal(Healing, Assert.Single(saved.ActivationEffects(true)).Parameter);
        Assert.Contains("Пока надето · Класс доспеха", saved.DisplayDescription());
    }

    [Fact]
    public void ChargedSpellsKeepCostsAndIdentitiesAfterLibraryChanges()
    {
        var library = Open().LoadLibrary();
        var first = SelfSpell([ArmorEffect()]);
        var second = SelfSpell([ArmorEffect()]);
        library.SaveSpell(first);
        library.SaveSpell(second);
        var item = new HomebrewMagicItem
        {
            Name = "Сфера", Category = "Другое", Rarity = "Редкий", MaxCharges = 3,
            Spells = [new(new(first.Id, first.Name, first.Level), 1), new(new(second.Id, second.Name, second.Level), 3)]
        };
        library.SaveMagicItem(item);
        library.DeleteSpell(first);
        var saved = Assert.Single(Open().LoadLibrary().MagicItems);
        Assert.Equal(item.Spells, saved.Spells);
        var fields = MainWindow.MagicItemFields([saved, Item()]);
        Assert.Same(saved, Assert.Single(fields.Apply(first.Name, 0, false)));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(2, 0)]
    [InlineData(2, -1)]
    [InlineData(2, 3)]
    public void InvalidSpellCostsCannotReplaceItem(int? maximum, int cost)
    {
        var library = Open().LoadLibrary();
        var original = Item();
        library.SaveMagicItem(original);
        Assert.Throws<ArgumentException>(() => library.SaveMagicItem(new HomebrewMagicItem
        {
            Id = original.Id, Name = original.Name, Category = "Кольцо", Rarity = "Редкий",
            MaxCharges = maximum, Spells = [new(new(Guid.NewGuid(), "Щит", 1), cost)]
        }));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().MagicItems), strict: true);
    }

    [Fact]
    public void InvalidItemConditionsAndReferencesAreRejected()
    {
        var spell = new ChargedSpell(new(Guid.NewGuid(), "Свет", 0), 1);
        HomebrewMagicItem Draft(List<ChargedSpell> spells, SelfEffect effect) => new()
        {
            Name = "Ключ", Category = "Другое", Rarity = "Редкий", Description = "Текст",
            MaxCharges = 2, Spells = spells, Effects = new(false, [effect])
        };
        var worn = ArmorEffect() with { When = ItemTrigger.Worn };
        Assert.Null(Draft([spell], worn).ValidationError());
        Assert.NotNull(Draft([spell, spell], worn).ValidationError());
        Assert.NotNull(Draft([new(null!, 1)], worn).ValidationError());
        Assert.NotNull(Draft([], ArmorEffect()).ValidationError());
        Assert.NotNull(Draft([], worn with { When = ItemTrigger.Attuned }).ValidationError());
        Assert.NotNull(Draft([], new() { Parameter = Healing, When = ItemTrigger.Worn, Amount = new(1) }).ValidationError());
    }
}
