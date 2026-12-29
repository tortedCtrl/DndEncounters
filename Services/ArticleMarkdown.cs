using System.Text.Json;

namespace DndEncounters;

// Разметка привязана к исходной строке статьи. Изменённый пользователем текст остаётся своим.
internal static class ArticleMarkdown
{
    private static readonly Dictionary<string, Dictionary<string, string>> Articles = Load();

    internal static string Format(string key, string text) =>
        Articles.TryGetValue(key, out var lines) ? lines.GetValueOrDefault(text, text) : text;

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        using var stream = typeof(ArticleMarkdown).Assembly.GetManifestResourceStream("Markdown2014.json")!;
        var data = JsonSerializer.Deserialize<Dictionary<string, string[]>>(stream)!;
        var result = new Dictionary<string, Dictionary<string, string>>();
        foreach (var (key, lines) in data)
        {
            var article = result[key] = new();
            foreach (var line in lines)
            {
                var plain = line.StartsWith("> ") || line.StartsWith("- ") ? line[2..] : line;
                article[plain.Replace("*", "").Replace("__", "")] = line;
            }
        }
        return result;
    }
}
