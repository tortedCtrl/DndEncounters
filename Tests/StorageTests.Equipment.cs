namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Fact]
    public void BackgroundKeepsSelectedItemsAndManualNotesAfterEquipmentChanges()
    {
        var library = Open().LoadLibrary();
        var first = new HomebrewEquipment { Name = "Ключ", Category = "Инструменты" };
        var second = new HomebrewEquipment { Name = "Ключ", Category = "Другое" };
        library.SaveEquipment(first);
        library.SaveEquipment(second);
        var background = new HomebrewBackground
        {
            Name = "Страж", Description = "Служба", Equipment = "10 зм",
            StartingEquipment = [new(first.Id, first.Name, 2), new(second.Id, second.Name, 1)]
        };
        library.SaveBackground(background);
        library.DeleteEquipment(first);
        library.SaveEquipment(new HomebrewEquipment { Id = second.Id, Name = "Отмычка", Category = second.Category });
        var saved = Assert.Single(Open().LoadLibrary().Backgrounds);
        Assert.Equal(background.StartingEquipment, saved.StartingEquipment);
        Assert.Equal("10 зм", saved.Equipment);
        var fields = MainWindow.BackgroundFields([saved]);
        fields.Filters.Single(f => f.Title == "Снаряжение").Selected.Add("Ключ");
        Assert.Same(saved, Assert.Single(fields.Apply("ключ", 0, false)));
    }

    [Fact]
    public void InvalidStartingItemsCannotReplaceBackground()
    {
        var library = Open().LoadLibrary();
        var original = new HomebrewBackground { Name = "Ремесленник", Description = "Мастер", Equipment = "Молоток" };
        library.SaveBackground(original);
        var item = new StartingItem(Guid.NewGuid(), "Молоток", 1);
        List<StartingItem>[] invalid = [[item, item], [item with { Quantity = 0 }], [item with { Quantity = -1 }],
            [item with { Id = Guid.Empty }], [item with { Name = "" }], [null!], null!];
        foreach (var list in invalid)
            Assert.Throws<ArgumentException>(() => library.SaveBackground(new HomebrewBackground
            {
                Id = original.Id, Name = original.Name, Description = original.Description, StartingEquipment = list
            }));
        Assert.Equivalent(original, Assert.Single(Open().LoadLibrary().Backgrounds), strict: true);
    }

    [Fact]
    public void EquipmentKeepsImageRollEffectsAndSpellsAcrossFolderSwitch()
    {
        var library = Open().LoadLibrary();
        var spell = SelfSpell([ArmorEffect()]);
        library.SaveSpell(spell);
        var gear = new HomebrewEquipment
        {
            Name = "Лук", Category = "Воинское дальнобойное оружие", Rarity = "Обычный",
            Properties = "Двуручное, Тяжёлое", Range = "100/300 фт.", Price = "10 зм", Weight = "2 фунта",
            ImagePath = Path.Combine(_root.FullName, "bow.png"), Description = "Лук охотника",
            Activation = "Действие", RequiresAttunement = true, AttunementCondition = "Охотник",
            MaxCharges = 3, Recharge = "На рассвете", Spells = [new(new(spell.Id, spell.Name, spell.Level), 2)],
            Roll = new(SpellRollKind.Damage, new(2, null, 1, 8), DamageType.Fire),
            Effects = new(true, [ArmorEffect() with { When = ItemTrigger.Held }])
        };
        File.WriteAllBytes(gear.ImagePath, [1, 2, 3]);
        library.SaveEquipment(gear);
        var empty = library.Store.OpenFolder(_root.CreateSubdirectory("empty").FullName);
        Assert.Empty(empty.Equipment);
        var saved = empty.Store.OpenFolder(Data);
        var bow = Assert.Single(saved.Equipment);
        Assert.Equivalent(gear, bow, strict: true);
        Assert.False(Path.IsPathRooted(bow.ImagePath));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(saved.Store.ResolveImagePath(bow.ImagePath)));
        Assert.Single(bow.EquippedEffects(false, true, true));
        Assert.Empty(saved.MagicItems);
    }

    [Fact]
    public void EquipmentDoesNotReplaceSameNamedMagicItem()
    {
        var library = Open().LoadLibrary();
        var vial = new HomebrewEquipment { Name = "Склянка", Category = "Склянка", Capacity = "100 мл" };
        library.SaveMagicItem(Item(vial.Name, vial.Id));
        library.SaveEquipment(vial);
        Assert.True(File.Exists(Path.Combine(Data, "homebrew_equipment", "Склянка.json")));
        var saved = Open().LoadLibrary();
        Assert.Equal("100 мл", Assert.Single(saved.Equipment).Capacity);
        saved.SaveEquipment(new HomebrewEquipment { Id = vial.Id, Name = "Флакон", Category = "Ёмкость" });
        var edited = Open().LoadLibrary();
        Assert.Equal("Флакон", Assert.Single(edited.Equipment).Name);
        edited.DeleteEquipment(edited.Equipment.Single());
        var reopened = Open().LoadLibrary();
        Assert.Empty(reopened.Equipment);
        Assert.Equal("Склянка", Assert.Single(reopened.MagicItems).Name);
    }

    [Fact]
    public void InvalidEquipmentCannotOverwriteSavedCard()
    {
        var library = Open().LoadLibrary();
        var shield = new HomebrewEquipment { Name = "Щит", Category = "Щит", ArmorClass = "+2" };
        library.SaveEquipment(shield);
        Assert.Throws<ArgumentException>(() => library.SaveEquipment(new HomebrewEquipment { Id = shield.Id, Name = "Щит" }));
        Assert.Throws<ArgumentException>(() => library.SaveEquipment(new HomebrewEquipment
            { Id = shield.Id, Name = "Щит", Category = "Щит", MaxCharges = 0 }));
        Assert.Equivalent(shield, Assert.Single(Open().LoadLibrary().Equipment), strict: true);
    }

    [Fact]
    public void EquipmentCombinesTypePropertyAndDamageFilters()
    {
        var blade = new HomebrewEquipment
        {
            Name = "Клинок", Category = "Простое рукопашное оружие", Properties = "Лёгкое, Метательное",
            Roll = new(SpellRollKind.Damage, new(0, null, 1, 4), DamageType.Fire)
        };
        var fields = MainWindow.EquipmentFields([blade, new() { Name = "Бутыль", Category = "Ёмкость" }]);
        fields.Filters.Single(f => f.Title == "Тип").Selected.Add(blade.Category);
        fields.Filters.Single(f => f.Title == "Свойства").Selected.Add("Метательное");
        fields.Filters.Single(f => f.Title == "Тип урона").Selected.Add("Огонь");
        Assert.Same(blade, Assert.Single(fields.Apply("лёгкое", 0, false)));
    }
}
