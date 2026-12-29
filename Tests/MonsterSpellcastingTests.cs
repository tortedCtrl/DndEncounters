namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Theory]
    [InlineData(9, 2, 9, 1)]
    [InlineData(16, 3, 14, 6)]
    [InlineData(20, 4, 17, 9)]
    public void SpellcastingUsesAbilityAndProficiency(int score, int proficiency, int dc, int attack)
    {
        Assert.Equal((dc, attack), Rules2014.SpellcastingBonuses(score, proficiency));
    }

    [Fact]
    public void SpellcastingSurvivesDeletingLibrarySpellsAndKeepsFreeText()
    {
        var library = Open().LoadLibrary();
        var spells = new[] { Spell(3, name: "Луч"), Spell(0), Spell(3, name: "Буря") };
        foreach (var spell in spells) library.SaveSpell(spell);
        var monster = new Monster
        {
            Name = "Архивариус", Traits = "Понимает все языки.", ChallengeRating = "5",
            Abilities = { ["Мудрость"] = 16, ["Интеллект"] = 8 },
            Spellcasting = new(9, "Мудрость", new() { [1] = 4, [3] = 1, [9] = 11 },
                spells.Select(s => new MonsterSpell(s.Id, s.Name, s.Level)).ToList())
        };
        library.Store.Save<Monster>("monsters.json", [monster]);
        foreach (var spell in spells) library.DeleteSpell(spell);
        var reopened = Open().LoadLibrary();
        Assert.Empty(reopened.Spells);
        var saved = Assert.Single(reopened.Monsters);
        Assert.Equal(monster.Traits, saved.Traits);
        Assert.Equivalent(monster.Spellcasting, saved.Spellcasting, strict: true);
        var text = MonsterTextBuilder.MonsterDetails(saved);
        Assert.Contains("Понимает все языки.", text);
        Assert.Contains("Архивариус — заклинатель 9-го уровня", text);
        Assert.Contains("Мудрость (СЛ спасброска от заклинаний 14, +6", text);
        Assert.Contains("***Использование заклинаний.***", text);
        Assert.Contains(string.Join(Environment.NewLine, "- **Заговоры (неограниченно):** __*Светлячки*__;",
            "- **1-й уровень (4 ячейки)**;", "- **3-й уровень (1 ячейка):** __*Буря*__, __*Луч*__;",
            "- **9-й уровень (11 ячеек)**."), text);
        Assert.Contains(MonsterTextBuilder.MonsterTraits(saved), text);
    }

    [Fact]
    public void SpellLinksKeepIdsForNamesakesAndDoNotParseFreeText()
    {
        var first = new MonsterSpell(Guid.NewGuid(), "Искра, свет", 1);
        var second = first with { Id = Guid.NewGuid() };
        var monster = new Monster
        {
            Traits = "Искра, свет", Actions = "Прыжок",
            Spellcasting = new(3, "Харизма", new() { [1] = 2 }, [first, second])
        };
        var (before, after) = MonsterTextBuilder.MonsterDetailParts(monster);
        Assert.EndsWith(monster.Traits, before);
        Assert.EndsWith(monster.Actions, after);
        var row = Assert.Single(MonsterTextBuilder.DescribeSpells(monster)!.Rows);
        Assert.Equal(new[] { first, second }, row.Spells);
        Assert.Equal(".", row.Ending);
    }

    [Fact]
    public void CasterWithoutSpellsHasNoEmptyList()
    {
        var monster = new Monster { Spellcasting = new(1, "Интеллект", [], []) };
        var description = MonsterTextBuilder.DescribeSpells(monster)!;
        Assert.Empty(description.Rows);
        Assert.EndsWith(".", description.Introduction);
        Assert.Contains("— ОСОБЕННОСТИ —", MonsterTextBuilder.MonsterDetails(monster));
    }

    [Fact]
    public void CombatSpellcastingIsIndependentOfTemplateAndClone()
    {
        var monster = new Monster
        {
            Spellcasting = new(5, "Харизма", new() { [2] = 3 }, [new(Guid.NewGuid(), "Туман", 2)])
        };
        var combat = new CombatState { Monsters = [EncounterMember.FromMonster(monster, "")] };
        CombatRules.CaptureParticipants(combat, [], [monster]);
        var copy = ModelCloner.CloneMonster(monster);
        copy.Spellcasting!.Slots.Clear();
        copy.Spellcasting.Spells.Clear();
        Assert.Single(monster.Spellcasting.Spells);
        Assert.Equal(3, monster.Spellcasting.Slots[2]);
        monster.Spellcasting.Spells.Clear();
        monster.Spellcasting.Slots[2] = 1;
        var saved = combat.Monsters[0].Snapshot!.Monster!.Spellcasting!;
        Assert.Equal(3, saved.Slots[2]);
        Assert.Equal("Туман", Assert.Single(saved.Spells).Name);
    }

    [Fact]
    public void OldTraitsAreNeverParsedAsSpellcasting()
    {
        Write("monsters/Old.json", """{"Name":"Старый маг","Traits":"Заклинатель 2-го уровня."}""");
        var monster = Assert.Single(Open().LoadLibrary().Monsters);
        Assert.Null(monster.Spellcasting);
        Assert.Equal("Заклинатель 2-го уровня.", MonsterTextBuilder.MonsterTraits(monster));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(21, 1, 1)]
    [InlineData(2, 0, 2)]
    [InlineData(2, 10, 2)]
    [InlineData(2, 1, -1)]
    public void InvalidCasterIsSkippedWithoutOverwritingItsFile(int level, int rank, int count)
    {
        var monster = new Monster { Spellcasting = new(level, "Интеллект", new() { [rank] = count }, []) };
        var json = System.Text.Json.JsonSerializer.Serialize(monster);
        var path = Write("monsters/Mage.json", json);
        var library = Open().LoadLibrary();
        Assert.Empty(library.Monsters);
        Assert.Single(library.Store.LoadWarnings);
        library.Store.Save("monsters.json", library.Monsters);
        Assert.Equal(json, File.ReadAllText(path));
    }
}
