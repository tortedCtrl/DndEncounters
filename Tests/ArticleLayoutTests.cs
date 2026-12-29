namespace DndEncounters.Tests;

public class ArticleLayoutTests
{
    private static readonly OriginCatalog Books = OriginCatalog.Books;

    [Fact]
    public void MarkdownKeepsTheOriginalWordingAndSpellLinks()
    {
        var human = Books.Races.Single(r => r.Name == "Человек");
        var speed = human.Description.Split('\n').First(s => s.StartsWith("Скорость."));
        Assert.StartsWith("***Скорость.***", ArticleMarkdown.Format(human.Id.ToString(), speed));
        var artist = Books.Backgrounds.Single(b => b.Name == "Артист");
        Assert.Contains(Books.Blocks(artist), b => ArticleMarkdown.Format(artist.Id.ToString(), b.Text)
            .StartsWith("**Владение навыками:** __Акробатика__"));
        var feat = Books.Feats.Single(f => f.Name == "Наследник внешних планов");
        Assert.StartsWith("**Требование:**", ArticleMarkdown.Format(feat.Id.ToString(), feat.Description.Split('\n')[0]));
        foreach (var article in ClassCatalog.Articles)
        {
            var texts = article.Blocks.Concat(article.Subclasses.SelectMany(s => s.Blocks)).Select(b => b.Text);
            Assert.Contains(texts, text => ArticleMarkdown.Format(article.DndSuPath, text).Contains("**"));
            foreach (var text in texts)
            {
                var formatted = ArticleMarkdown.Format(article.DndSuPath, text);
                if (formatted == text) continue;
                if (formatted.StartsWith("- ") || formatted.StartsWith("> ")) formatted = formatted[2..];
                Assert.Equal(text, formatted.Replace("*", "").Replace("__", ""));
            }
        }
    }

    [Fact]
    public void EveryRaceHasSectionsAndHumanMenuTargetsRealHeadings()
    {
        foreach (var race in Books.Races)
            Assert.Contains(Books.Blocks(race), block => block.Heading > 0);
        var person = Books.Races.Single(r => r.Name == "Человек");
        var blocks = Books.Blocks(person).ToArray();
        var menu = blocks.Where(x => x.Menu).ToList();
        Assert.Equal(["Человеческие имена и этносы", "Особенности людей",
            "Альтернативные особенности людей", "Разновидности людей"],
            menu.Where(x => x.Heading == 1).Select(x => x.Text));
        Assert.Equal(2, Assert.Single(blocks, x => x.Text == "Дамарец").Heading);
        Assert.Equal(9, menu.Skip(1).TakeWhile(x => x.Heading == 2).Count());
    }

    [Fact]
    public void ImportedTablesAreRectangularAndKeepEveryCell()
    {
        static string Normalize(string text) => new(text.Where(c => c != '|' && !char.IsWhiteSpace(c)).ToArray());
        void Check(IEnumerable<CharacterOrigin> items, int expected)
        {
            int count = 0;
            foreach (var item in items)
            {
                var blocks = Books.Blocks(item).ToArray();
                Assert.DoesNotContain(blocks, b => b.Text.Contains(" | "));
                foreach (var block in blocks.Where(b => b.Rows != null))
                {
                    var rows = block.Rows!;
                    Assert.True(rows.Length > 1 && rows[0].Length >= 2);
                    Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
                    Assert.Contains(Normalize(string.Concat(rows.SelectMany(row => row))), Normalize(item.Description));
                    count++;
                }
            }
            Assert.Equal(expected, count);
        }
        Check(Books.Races, 134);
        Check(Books.Feats, 7);
        Check(Books.Backgrounds, 376);
    }

    [Fact]
    public void OuterPlanesTableWorksInSavedSheetAndCustomTextStaysIntact()
    {
        var feat = Books.Feats.Single(f => f.Name == "Наследник внешних планов");
        var hero = new Hero { Sheet = new CharacterSheet { Feats = [feat] } };
        var snapshot = hero.CopyForEditing().Sheet!.Feats.Single();
        var rows = Assert.Single(Books.Blocks(snapshot), b => b.Rows != null).Rows!;
        Assert.Equal(6, rows.Length);
        Assert.Equal(["План", "Сопротивление урону", "Заговор"], rows[0]);
        Assert.Equal("Психическая энергия", rows[^1][1]);
        var changed = new HomebrewFeat { Id = feat.Id, Description = "Собственный текст" };
        Assert.Equal(changed.Description, Assert.Single(Books.Blocks(changed)).Text);
    }
}
