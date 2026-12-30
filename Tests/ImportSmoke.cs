namespace DndEncounters.Tests;
public sealed partial class StorageTests
{
    [Fact]
    public void ImportSmoke()
    {
        var store = new AppDataStore(_root.FullName, Data);
        var library = store.LoadLibrary();
        foreach (var card in new SaveRecord[] { new Monster { Name = "A" }, new Hero { Name = "A" }, new Encounter { Name = "A" } })
        {
            var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(card, card.GetType());
            store.ImportCard(library, bytes);
            Assert.Throws<IOException>(() => store.ImportCard(library, bytes));
        }
        Assert.Single(store.LoadLibrary().Monsters);
        Assert.Single(store.LoadLibrary().Heroes);
        Assert.Single(store.LoadLibrary().Encounters);
    }
}
