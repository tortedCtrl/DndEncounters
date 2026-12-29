namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    private static HomebrewEquipment BookItem(string name) => Equipment2014.Items.Single(x => x.Name == name);

    [Fact]
    public void EquipmentCatalogHasDistinctValidCardsAndToolTasks()
    {
        var items = Equipment2014.Items.ToArray();
        Assert.Equal(223, items.Length);
        Assert.Equal(items.Length, items.Select(x => x.Id).Distinct().Count());
        Assert.Equal(items.Length, items.Select(x => x.Name).Distinct().Count());
        Assert.Equal(37, items.Count(Equipment2014.Tool));
        foreach (var item in items)
        {
            Assert.Null(item.ValidationError());
            Assert.Equal(2014, item.Edition);
            Assert.StartsWith("https://dnd.su/", item.Source);
            if (Equipment2014.Tool(item))
            {
                Assert.NotEmpty(item.ToolActions);
                Assert.False(Equipment2014.CanUse(new(), item));
            }
            if (item.Category.Contains("оружие") || item.Category.EndsWith("доспех") || item.Category == "Щит")
                Assert.NotEmpty(item.RequiredProficiency);
            if (item.Category == "Расходный материал") Assert.True(Equipment2014.CanUse(new(), item));
        }
    }

    [Fact]
    public void ProficiencyGatesUseAndPreviouslyEquippedArmor()
    {
        var wizard = Character(("Волшебник", 2));
        var gear = new Gear { Equipment = BookItem("Латы") };
        wizard.Gear.Add(gear);
        Assert.Throws<ArgumentException>(() => HeroRules2014.Wear(wizard, gear));
        gear.Worn = true;
        Assert.Equal(12, new HeroStats(wizard).Armor);
        wizard.Fields["Доспехи"] = "Тяжелые доспехи";
        Assert.Equal(18, new HeroStats(wizard).Armor);
        Assert.False(Equipment2014.CanUse(wizard, BookItem("Длинный меч")));
        Assert.True(Equipment2014.CanUse(wizard, BookItem("Арбалет, лёгкий")));
        Assert.True(Equipment2014.CanUse(Character(("Воин", 1)), BookItem("Длинный меч")));
        Assert.False(Equipment2014.CanUse(Character(("Волшебник", 1), ("Воин", 1)), gear.Item));
        wizard.Race = OriginCatalog.Books.Races.Single(r => r.Name == "Эльф");
        wizard.Fields["Подраса"] = "Лесной эльф";
        Assert.True(Equipment2014.CanUse(wizard, BookItem("Длинный меч")));
    }

    [Fact]
    public void ToolExpertiseDoublesMasteryOnlyOnce()
    {
        var s = Character(("Воин", 5));
        var tools = BookItem("Воровские инструменты");
        int Check() => Equipment2014.ToolBonus(s, new(s), tools, "Ловкость");
        Assert.Throws<ArgumentException>(() => Check());
        s.Background = OriginCatalog.Books.Backgrounds.Single(x => x.Name == "Беспризорник");
        Assert.Equal(5, Check());
        s.Fields[Equipment2014.TrainingKey(tools)] = "Компетентность";
        Assert.Equal(8, Check());
        s.Fields["Компетентность в инструментах"] = tools.Name;
        Assert.Equal(8, Check());
        Assert.Equal(2, Equipment2014.Rank(Character(("Изобретатель", 6)), tools));
        Assert.False(Equipment2014.CanUse(s, BookItem("Инструменты кузнеца")));
    }

    [Fact]
    public void PotionSpendsOneAndHonorsBothAutomationSettings()
    {
        var s = Character(("Воин", 5));
        var potion = new Gear { Equipment = BookItem("Зелье лечения [Potion of Healing]"), Quantity = 2 };
        s.Gear.Add(potion);
        s.Current = 1;
        Equipment2014.Consume(s, potion, new(Effects:false, ItemCharges:false));
        Assert.Equal(1, s.Current);
        Assert.Equal(2, potion.Quantity);
        Equipment2014.Consume(s, potion, new());
        Assert.InRange(s.Current!.Value, 5, 11);
        Assert.Equal(1, potion.Quantity);
        Equipment2014.Consume(s, potion, new());
        Assert.Empty(s.Gear);
        Assert.Throws<ArgumentException>(() => Equipment2014.Consume(s, potion, new()));
    }

    [Fact]
    public void BackgroundNamesStaySeparateFromEquipment()
    {
        var backgrounds = OriginCatalog.Books.Backgrounds.Where(x => x.Equipment.Length > 0).ToArray();
        Assert.Equal(84, backgrounds.Length);
        Assert.All(backgrounds, x => Assert.NotEmpty(Equipment2014.BackgroundItems(x)));
        var names = Equipment2014.BackgroundItems(backgrounds.Single(x => x.Name == "Беспризорник")).ToList();
        Assert.Contains("карта города, в котором вы выросли", names);
        Assert.DoesNotContain(Equipment2014.Items, x => x.Name == "ручная мышь");
    }
}
