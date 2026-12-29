using System.Text;

namespace DndEncounters;

// Подмножество Markdown с внешними | и обязательной строкой-разделителем.
// Позиции относятся к исходному тексту (включая CRLF) для правки по курсору.
internal sealed record TextTable(int Start, int End, List<string[]> Rows)
{
    internal static List<string[]> Percentile(int step)
    {
        if (step is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(step));
        var rows = new List<string[]> { new[] { "d100", "Эффект" } };
        for (var n = 1; n <= 100; n += step)
            rows.Add([step == 1 ? $"{n:00}" : $"{n:00}–{n + 1:00}", ""]);
        return rows;
    }

    internal static string Format(List<string[]> rows)
    {
        static string Escape(string value) => value.Replace("\\", "\\\\").Replace("|", "\\|").ReplaceLineEndings("\\n");
        var lines = rows.Select(row => "| " + string.Join(" | ", row.Select(Escape)) + " |").ToList();
        lines.Insert(1, "| " + string.Join(" | ", rows[0].Select(_ => "---")) + " |");
        return string.Join(Environment.NewLine, lines);
    }

    private static string[]? Cells(string line)
    {
        if (line.Length < 3 || line[0] != '|' || line[^1] != '|') return null;
        var cells = new List<string>();
        var cell = new StringBuilder();
        for (var i = 1; i < line.Length; i++)
        {
            if (line[i] == '|')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else if (line[i] == '\\' && i + 1 < line.Length && line[i + 1] is '|' or '\\' or 'n')
            {
                var escaped = line[++i];
                cell.Append(escaped == 'n' ? '\n' : escaped);
            }
            else cell.Append(line[i]);
        }
        return cell.Length == 0 && cells.Count is >= 2 and <= 12 ? cells.ToArray() : null;
    }

    internal static IEnumerable<TextTable> Find(string text)
    {
        if (!text.Contains('|')) yield break;
        var lines = text.Split('\n');
        var starts = new int[lines.Length];
        for (var i = 1; i < lines.Length; i++) starts[i] = starts[i - 1] + lines[i - 1].Length + 1;
        for (var i = 0; i + 2 < lines.Length; i++)
        {
            var header = Cells(lines[i].Trim());
            if (header == null || Cells(lines[i + 1].Trim()) is not { } separator ||
                separator.Length != header.Length || separator.Any(s => s.Length < 3 || s.Any(c => c != '-'))) continue;
            var rows = new List<string[]> { header };
            var j = i + 2;
            while (j < lines.Length && Cells(lines[j].Trim()) is { } row && row.Length == header.Length)
            {
                rows.Add(row);
                j++;
            }
            if (rows.Count < 2) continue;
            yield return new(starts[i], starts[j - 1] + lines[j - 1].TrimEnd('\r').Length, rows);
            i = j - 1;
        }
    }

    internal static (string Text, int Caret) Insert(string text, int caret, TextTable? original, List<string[]> rows)
    {
        var start = original?.Start ?? caret;
        var end = original?.End ?? caret;
        var table = Format(rows);
        if (original == null)
        {
            if (start > 0 && (text[start - 1] != '\n' || text.AsSpan(0, start).TrimEnd().EndsWith("|")))
                table = Environment.NewLine + table;
            if (end == text.Length || text[end] is not ('\r' or '\n')) table += Environment.NewLine;
        }
        return (text[..start] + table + text[end..], start + table.Length);
    }
}
