namespace DndEncounters.Tests;

public sealed partial class StorageTests
{
    [Theory]
    [InlineData("Изобретатель", "Известные инфузии", "Инфузии предметов")]
    [InlineData("Варвар", "Ярость", "Урон ярости")]
    [InlineData("Монах", "Боевые искусства", "Очки ци", "Скорость без доспехов")]
    [InlineData("Друид", "Дикий облик", "Длительность облика")]
    [InlineData("Следопыт", "Избранные враги", "Избранные местности")]
    public void IndependentResourcesHaveSeparateColumns(string name, params string[] titles)
    {
        var article = ClassCatalog.Articles.Single(a => a.Profile.Name == name);
        Assert.Equal(titles, article.ResourceColumns.Select(c => c.Title));
    }

    [Fact]
    public void ArtificerInfusionLimitsAdvanceIndependentlyOfSpellSlots()
    {
        var article = ClassCatalog.Articles.Single(a => a.Profile.Name == "Изобретатель");
        for (var level = 1; level <= 20; level++)
        {
            var (known, items) = level switch
            {
                1 => ("—", "—"), <= 5 => ("4", "2"), <= 9 => ("6", "3"),
                <= 13 => ("8", "4"), <= 17 => ("10", "5"), _ => ("12", "6")
            };
            Assert.Equal(known, article.ResourceColumns[0].Values[level - 1]);
            Assert.Equal(items, article.ResourceColumns[1].Values[level - 1]);
        }
        var hint = ClassRules2014.Hint(article.Profile, 2);
        Assert.Contains("Известные инфузии — 4", hint);
        Assert.Contains("Инфузии предметов — 2", hint);
    }

    [Fact]
    public void FullArticlesHaveWorkingTargetsAndSpellCards()
    {
        var ids = new HashSet<string>();
        var count = 0;
        var tables = 0;
        foreach (var article in ClassCatalog.Articles)
        {
            Assert.Equal(20, article.Links.Length);
            foreach (var link in article.Links.SelectMany(row => row))
                Assert.Contains(article.Blocks, b => b.Anchor == link.Anchor);
            foreach (var block in article.Blocks.Concat(article.Subclasses.SelectMany(s => s.Blocks)))
            {
                if (block.Rows != null) tables++;
                foreach (var text in (block.Rows ?? []).SelectMany(r => r).Append(block.Text))
                {
                    var links = System.Text.RegularExpressions.Regex.Matches(text, @"⟦(\d+)\|([^⟧]+)⟧");
                    Assert.Equal(text.Count(ch => ch == '⟦'), links.Count);
                    foreach (System.Text.RegularExpressions.Match link in links)
                    {
                        var id = link.Groups[1].Value;
                        Assert.False(string.IsNullOrWhiteSpace(ClassCatalog.Spells[id].Name));
                        ids.Add(id);
                        count++;
                    }
                }
            }
        }
        Assert.Equal(145, tables);
        Assert.Equal(874, count);
        Assert.Equal(280, ids.Count);
        Assert.True(ids.SetEquals(ClassCatalog.Spells.Keys));
    }

    [Fact]
    public void ValorHasTwoSeparateThirdLevelFeaturesWithBodies()
    {
        var valor = ClassCatalog.Articles.Single(a => a.Profile.Name == "Бард")
            .Subclasses.Single(s => s.Anchor == "college.valor");
        foreach (var name in new[] { "ДОПОЛНИТЕЛЬНЫЕ НАВЫКИ", "БОЕВОЕ ВДОХНОВЕНИЕ" })
        {
            Assert.Contains(name, valor.Features[3]);
            var index = Array.FindIndex(valor.Blocks, b => b.Heading == 3 && b.Text == name);
            Assert.True(index >= 0);
            Assert.StartsWith("3-й уровень", valor.Blocks[index + 1].Text);
            Assert.True(valor.Blocks[index + 2].Text.Length > 60);
        }
    }

    [Fact]
    public void LibraryShipsOneFilePerCoreClassWithSourceAndProgression()
    {
        Assert.Empty(ClassCatalog.Warnings);
        var articles = ClassCatalog.Articles;
        Assert.Equal(13, articles.DistinctBy(a => a.Profile.Name).Count());
        Assert.Equal(13, articles.DistinctBy(a => a.DndSuPath).Count());
        Assert.Equal(118, articles.Sum(a => a.Subclasses.Length));
        foreach (var article in articles)
        {
            Assert.Equal(2014, article.Edition);
            Assert.Matches(@"^\d+-[a-z]+$", article.DndSuPath);
            if (article.Profile.Name == "Изобретатель") Assert.Contains("Tasha", article.Attribution);
            else Assert.Contains("creativecommons.org/licenses/by/4.0", article.Attribution);
            Assert.Equal(article.Subclasses.Length, article.Subclasses.DistinctBy(s => s.Name).Count());
            Assert.Equal(article.Subclasses.Length, article.Subclasses.DistinctBy(s => s.Anchor).Count());
            foreach (var sub in article.Subclasses)
            {
                Assert.Matches(@"^(college|primal|archetype|tradition|circle|domain|patron|oath|origin|specialist)\.[a-z-]+$", sub.Anchor);
                var required = article.Profile.SubclassLevels.AsEnumerable();
                if (sub.Name == "Круг земли") required = required.Append(3);
                Assert.Equal(required.Order(), sub.Features.Keys.Order());
                Assert.Contains(sub.Blocks, block => block.Heading > 0);
                Assert.Equal(sub.Name is "Мистический рыцарь" or "Мистический ловкач" ? ClassMagic.Third : ClassMagic.None, sub.Magic);
                Assert.DoesNotContain("Homebrew", sub.Source);
                Assert.DoesNotContain("Unearthed Arcana", sub.Source);
            }
            Assert.NotEmpty(TextTable.Find(article.Reference));
            Assert.Contains(1, article.Features.Keys);
            var levels = article.Progression();
            Assert.Equal(20, levels.Length);
            for (var n = 1; n <= 20; n++)
            {
                Assert.Equal(article.Profile.ImprovesAt(n), levels[n - 1].Features.Contains("Повышение характеристик"));
                foreach (var column in article.ResourceColumns)
                    Assert.False(string.IsNullOrWhiteSpace(column.Values[n - 1]));
            }
            Assert.Contains(article.Subclass, levels[article.Profile.SubclassLevels[0] - 1].Features);
        }
    }

    [Fact]
    public void BardHasAllCollegesAndEverySongAndInspirationUpgrade()
    {
        var bard = ClassCatalog.Articles.Single(a => a.Profile.Name == "Бард");
        Assert.Equal(["Коллегия доблести", "Коллегия знаний", "Коллегия мечей", "Коллегия очарования",
            "Коллегия шёпотов", "Коллегия красноречия", "Коллегия созидания", "Коллегия духов"],
            bard.Subclasses.Select(s => s.Name));
        Assert.Equal([3, 6, 14], bard.Profile.SubclassLevels);
        foreach (var (song, inspiration, die) in new[] { (2, 1, 6), (9, 5, 8), (13, 10, 10), (17, 15, 12) })
        {
            Assert.Contains(bard.AtLevel(song), f => f.Name == $"Песнь отдыха (к{die})" && !f.Optional);
            Assert.Contains(bard.AtLevel(inspiration), f => f.Name == $"Вдохновение барда (к{die})" && !f.Optional);
            Assert.Contains($"Песнь отдыха (к{die})", ClassRules2014.Hint(bard.Profile, song));
        }
        Assert.Contains(bard.AtLevel(2), f => f.Name == "Магическое вдохновение" && f.Optional);
    }

    [Theory]
    [InlineData("Бард", 8, 21)]
    [InlineData("Варвар", 9, 17)]
    [InlineData("Воин", 10, 12)]
    [InlineData("Волшебник", 13, 6)]
    [InlineData("Друид", 7, 11)]
    [InlineData("Жрец", 14, 15)]
    [InlineData("Колдун", 9, 11)]
    [InlineData("Монах", 10, 22)]
    [InlineData("Паладин", 9, 16)]
    [InlineData("Плут", 9, 13)]
    [InlineData("Следопыт", 8, 25)]
    [InlineData("Чародей", 8, 10)]
    [InlineData("Изобретатель", 4, 11)]
    public void OfficialClassCoverage(string name, int subclasses, int features)
    {
        var article = ClassCatalog.Articles.Single(a => a.Profile.Name == name);
        Assert.Equal(subclasses, article.Subclasses.Length);
        Assert.True(article.Features.Values.Sum(level => level.Length) >= features);
    }

    [Theory]
    [InlineData("Subclasses")]
    [InlineData("Features")]
    public void IncompleteBardFileUsesCompleteBuiltInArticle(string missing)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Library", "Classes", "2014", "bard.json"));
        var local = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        if (missing == "Subclasses") local["Subclasses"]!.AsArray().RemoveAt(0);
        else local["Features"]!.AsObject().Remove("9");
        var path = Write("bard.json", local.ToJsonString());
        var warnings = new List<string>();
        var bard = ClassCatalog.Load(Data, warnings).Single(a => a.Profile.Name == "Бард");
        Assert.Contains("bard.json", warnings);
        Assert.Equal(8, bard.Subclasses.Length);
        Assert.Contains(bard.AtLevel(9), f => f.Name == "Песнь отдыха (к8)");
        Assert.Equal(local.ToJsonString(), File.ReadAllText(path));
    }

    [Fact]
    public void MissingOrDamagedReferenceFilesFallBackWithoutOverwriting()
    {
        var path = Write("bard.json", "{");
        var wizard = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Library", "Classes", "2014", "wizard.json"));
        var local = System.Text.Json.Nodes.JsonNode.Parse(wizard)!;
        local["Description"] = "Проверка чтения";
        Write("wizard.json", local.ToJsonString());
        Write("fighter.json", wizard);
        var warnings = new List<string>();
        var loaded = ClassCatalog.Load(Data, warnings);
        Assert.Equal(13, loaded.Length);
        Assert.Equal(12, warnings.Count);
        Assert.Contains("bard.json", warnings);
        Assert.Contains("fighter.json", warnings);
        Assert.StartsWith("Проверка чтения", loaded.Single(a => a.Profile.Name == "Волшебник").Description);
        Assert.Equal("{", File.ReadAllText(path));
        Assert.Equal(3, Directory.GetFiles(Data).Length);
    }
}
