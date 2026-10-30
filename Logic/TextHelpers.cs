using System.Globalization;

namespace DndEncounters;

/// <summary>Разбор и форматирование чисел и текста.</summary>
public static class TextHelpers
{
    public static string FormatXp(int xp) => xp.ToString("N0", CultureInfo.CurrentCulture);

    public static List<string> SplitChoices(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

    public static int? ParseInt(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : null;

    public static string FormatModifier(int value) => value >= 0 ? $"+{value}" : value.ToString(CultureInfo.InvariantCulture);

    public static string SafePdfName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var result = new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim('.', ' ');
        return string.IsNullOrWhiteSpace(result) ? "monster" : result;
    }
}
