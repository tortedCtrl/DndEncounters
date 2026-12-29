namespace DndEncounters.Tests;

public class SpellChoicesTests
{
    [Fact]
    public void MixedClassListKeepsCustomNamesAndDoesNotSelectParent()
    {
        var (selected, other) = SpellChoices.Read("бард, Плут — Мистический ловкач, Мой бард",
            SpellChoices.Classes.Concat(SpellChoices.Subclasses), ',');
        Assert.True(selected.SetEquals(["Бард", "Плут — Мистический ловкач"]));
        Assert.Equal("Мой бард", other);
        Assert.Distinct(SpellChoices.Subclasses);
    }

    [Fact]
    public void CastingTimeRetainsReactionTriggerWithCommas()
    {
        var (selected, other) = SpellChoices.Read("1 действие; 1 реакция; когда враг виден, но далеко",
            SpellChoices.CastingTimes, ';');
        Assert.True(selected.SetEquals(["1 действие", "1 реакция"]));
        Assert.Equal("когда враг виден, но далеко", other);
    }
}
