using System.Text.Json;

namespace DndEncounters;

internal sealed record OriginCatalog(HomebrewRace[] Races, HomebrewFeat[] Feats, HomebrewBackground[] Backgrounds)
{
    internal static OriginCatalog Books { get; } = Load();

    // Номера строк относятся только к неизменённому тексту справочника.
    private sealed record Part(int Start, int Count, int Level = 0, bool Menu = false, string[][]? Rows = null, int Prefix = 0);
    private static readonly Dictionary<Guid, Part[]> Layout = LoadLayout();

    private static Dictionary<Guid, Part[]> LoadLayout()
    {
        using var stream = typeof(OriginCatalog).Assembly.GetManifestResourceStream("OriginLayout2014.json")!;
        return JsonSerializer.Deserialize<Dictionary<Guid, Part[]>>(stream)!;
    }

    internal IEnumerable<ArticleBlock> Blocks(CharacterOrigin item)
    {
        var original = item switch
        {
            HomebrewRace => (CharacterOrigin?)Races.FirstOrDefault(x => x.Id == item.Id),
            HomebrewFeat => Feats.FirstOrDefault(x => x.Id == item.Id),
            _ => Backgrounds.FirstOrDefault(x => x.Id == item.Id)
        };
        if (original?.Description != item.Description)
        {
            yield return new(item.DisplayDescription());
            yield break;
        }
        var lines = item.Description.Split('\n');
        int cursor = 0;
        foreach (var part in Layout.GetValueOrDefault(item.Id) ?? [])
        {
            while (cursor < part.Start) yield return new(lines[cursor++]);
            if (part.Rows != null) yield return new(Rows: part.Rows);
            else if (part.Level > 0)
            {
                var line = lines[cursor];
                if (part.Prefix == 0) yield return new(line, part.Level, Menu: part.Menu);
                else
                {
                    yield return new(line[..part.Prefix], part.Level, Menu: part.Menu);
                    yield return new(line[part.Prefix..].TrimStart());
                }
            }
            // Названия из меню сайта заменяются кнопками у соответствующих заголовков.
            cursor += part.Count;
        }
        while (cursor < lines.Length) yield return new(lines[cursor++]);
    }

    private static OriginCatalog Load()
    {
        using var stream = typeof(OriginCatalog).Assembly.GetManifestResourceStream("Origins2014.json")!;
        return JsonSerializer.Deserialize<OriginCatalog>(stream)!;
    }
}
