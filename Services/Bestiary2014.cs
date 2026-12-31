using System.Text.Json;

namespace DndEncounters;

internal static class Bestiary2014
{
    internal static readonly IReadOnlyList<Monster> Cards = Load();

    private static Monster[] Load()
    {
        var assembly = typeof(Bestiary2014).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Bestiary2014.", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<Monster>(stream)
                    ?? throw new JsonException($"Пустая карточка монстра {name}");
            }).OrderBy(m => m.Name).ThenBy(m => m.Source).ToArray();
    }
}
