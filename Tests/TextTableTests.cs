namespace DndEncounters.Tests;

public class TextTableTests
{
    [Theory]
    [InlineData(2, 50, "01–02", "99–100")]
    [InlineData(1, 100, "01", "100")]
    public void PercentileTemplateCoversAllResults(int step, int count, string first, string last)
    {
        var rows = TextTable.Percentile(step);
        var parsed = Assert.Single(TextTable.Find(TextTable.Format(rows)));
        Assert.Equal(count + 1, parsed.Rows.Count);
        Assert.Equal(first, parsed.Rows[1][0]);
        Assert.Equal(last, parsed.Rows[^1][0]);
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void EditingPreservesSurroundingTextAndOtherTables(string newline)
    {
        List<string[]> values = [["к6", "Результат"], ["1", "**Лёд** | свет\nпуть\\ночь"]];
        var table = TextTable.Format(values).ReplaceLineEndings(newline);
        var prefix = "до" + newline + table + newline + "раздел" + newline;
        var suffix = newline + "после";
        var text = prefix + table + suffix;
        var parsed = TextTable.Find(text).ToList();
        Assert.Equal(2, parsed.Count);
        Assert.Equal(values[1], parsed[1].Rows[1]);
        var result = TextTable.Insert(text, 0, parsed[1], TextTable.Percentile(2));
        Assert.Equal(prefix + TextTable.Format(TextTable.Percentile(2)) + suffix, result.Text);
    }

    [Fact]
    public void RepeatedInsertionsKeepTablesSeparate()
    {
        var rows = TextTable.Percentile(2);
        var first = TextTable.Insert("", 0, null, rows);
        var second = TextTable.Insert(first.Text, first.Caret, null, rows);
        Assert.Equal(2, TextTable.Find(second.Text).Count());
    }

    [Fact]
    public void PartialTableIsOrdinaryTextAndInsertionKeepsBothSides()
    {
        Assert.Empty(TextTable.Find("| а | б |\n| --- | --- |\n| нет |"));
        var result = TextTable.Insert("ДоПосле", 2, null, [["A", "B"], ["1", "2"]]);
        var table = Assert.Single(TextTable.Find(result.Text));
        Assert.Equal("До", result.Text[..table.Start].Trim());
        Assert.Equal("После", result.Text[result.Caret..]);
    }
}
