namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Theory]
    [InlineData("поясной кошель с 15 зм", "ЗМ", 15)]
    [InlineData("кошелёк с 25 зм", "ЗМ", 25)]
    [InlineData("кошель с 1 пм (монета номиналом 10 зино)", "ПМ", 1)]
    [InlineData("кожаный кошель с 10 зм", "ЗМ", 10)]
    [InlineData("поясной кошель, содержащий 10 зм", "ЗМ", 10)]
    public void PurseRecognizesOnlyNamedCurrency(string line, string currency, int amount)
    {
        Assert.Equal((currency, amount), Equipment2014.Purse(line));
        Assert.Null(Equipment2014.Purse("кошель с камнями"));
    }

    [Fact]
    public void IncompleteCardSurvivesRestartWithoutReplacingOriginal()
    {
        var store = Open();
        var library = store.LoadLibrary();
        var original = Spell();
        library.SaveSpell(original);
        var draft = store.CreateDraft(new HomebrewSpell { Id = original.Id, Description = "Не закончено" });
        store.Save<EditorDraft>("editor_drafts.json", [draft], draft.Id);
        var restored = Open().LoadLibrary();
        var saved = Assert.Single(restored.EditorDrafts);
        var copy = restored.Store.ReadDraft<HomebrewSpell>(saved);
        Assert.Equal(original.Id, Assert.Single(restored.Spells).Id);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.NotEqual(copy.Id, restored.Store.ReadDraft<HomebrewSpell>(saved).Id);
        Assert.Equal("Не закончено", copy.Description);
        restored.Store.Save<EditorDraft>("editor_drafts.json", [], saved.Id);
        Assert.Empty(Open().LoadLibrary().EditorDrafts);
    }

    [Fact]
    public async Task SpellTableSurvivesCardExportAndImport()
    {
        var store = Open();
        var library = store.LoadLibrary();
        var card = new HomebrewSpell
        {
            Name = "Свет", School = "Иллюзия", Duration = "Мгновенно", Range = "На себя",
            CastingTime = "1 действие", Description = "Описание", Verbal = true,
            Tables = [new ArtifactPower("Цвет", ArtifactMode.Dice, [new(2,"Белый",[]), new(6,"Синий",[])])]
        };
        using var buffer = new MemoryStream();
        await store.ExportCard(buffer, card);
        store.ImportCard(library, buffer.ToArray());
        var table = Assert.Single(Assert.Single(Open().LoadLibrary().Spells).Tables!);
        Assert.Equal(6, table.Rows.Last().Through);
        Assert.Equal(ArtifactMode.Dice, table.Mode);
    }
}
