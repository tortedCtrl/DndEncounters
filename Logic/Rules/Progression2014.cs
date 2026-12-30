using System.Text.RegularExpressions;

namespace DndEncounters;

internal static class Progression2014
{
    internal const string Fighting = "Боевой стиль";
    internal record Option(string Name,string Text,bool Variant);
    internal record Group(string Title,int Count,Option[] Options)
    {
        public string Key(HeroClass c,int index) => $"Умения/{c.Name}/{Title}/{index}";
        public IEnumerable<Option> Chosen(CharacterSheet s,HeroClass c) =>
            Options.Where(o => Enumerable.Range(0,Count).Any(i => s.Get(Key(c,i)) == o.Name));
    }
    internal static int Styles(HeroClass c) => c.Custom != null ? 0 : c.Name switch
    {
        "Воин" => c.Subclass == "Чемпион" && c.Level >= 10 ? 2 : 1,
        "Паладин" or "Следопыт" when c.Level >= 2 => 1,
        "Бард" when c.Subclass == "Коллегия мечей" && c.Level >= 3 => 1,
        _ => 0
    };
    internal static bool Style(CharacterSheet s,string name) => s.Classes.Any(c =>
        Enumerable.Range(0,Styles(c)).Any(i => s.Get($"Умения/{c.Name}/{Fighting}/{i}") == name));
    internal static string? Cantrips(CharacterSheet s,HeroClass c) =>
        c.Name == "Паладин" && Style(s,"Благословенный воин") ? "Жрец" :
        c.Name == "Следопыт" && Style(s,"Воин-друид") ? "Друид" : null;

    // Выборы используют заголовки и описания встроенной статьи нужной редакции.
    private static IEnumerable<Option> Section(ClassArticle article,string title,int heading,int limit,int standard,int level)
    {
        var blocks = article.Blocks;
        int start = Array.FindLastIndex(blocks,b => b.Text == title && b.Heading < heading);
        if (start < 0) yield break;
        int count = 0;
        for (int i = start+1;i < blocks.Length && count < limit;i++)
        {
            if (blocks[i].Heading > 0 && blocks[i].Heading < heading) break;
            if (blocks[i].Heading != heading) continue;
            var description = string.Join("\n",blocks.Skip(i+1).TakeWhile(b => b.Heading == 0).Select(b => b.Text));
            var required = Regex.Match(description,@"^Требовани[ея].*?(\d+)(?:-й)?\s+уровень",RegexOptions.IgnoreCase);
            if (required.Success && int.Parse(required.Groups[1].Value) > level) continue;
            yield return new(blocks[i].Text,description,count++ >= standard);
        }
    }

    private static Option[] Named(string names) => names.Split('|').Select(n => new Option(n,n,false)).ToArray();
    private static IEnumerable<Option> Paragraphs(IEnumerable<ArticleBlock> blocks,int level)
    {
        bool extra = false;
        foreach (var b in blocks)
        {
            if (b.Text == "Варианты приёмов") extra = true;
            if (b.Heading != 0) continue;
            var text = b.Text.TrimStart('•',' ');
            int end = text.IndexOf(". ",StringComparison.Ordinal);
            if (end < 2 || end > 70) continue;
            string title = text[..end];
            var requirement = Regex.Match(title,@"(\d+)(?:-й)? уров");
            if (requirement.Success && int.Parse(requirement.Groups[1].Value)>level) continue;
            yield return new(title.Split('(')[0].Trim(),text,extra);
        }
    }

    internal const string Technique = "Превосходная техника";
    private static Option[] Maneuvers(ClassArticle a,int level) => Paragraphs(
        a.Blocks.SkipWhile(b => b.Text != "Боевые приёмы").Skip(2).TakeWhile(b => b.Heading != 2),level).ToArray();

    internal static IEnumerable<Group> Groups(HeroClass c,CharacterSheet? sheet = null)
    {
        if (c.Article is not {} a) yield break;
        if (Styles(c) > 0)
        {
            bool bard = c.Name == "Бард";
            var source = bard ? ClassCatalog.Articles.First(x => x.Profile.Name == "Воин") : a;
            var styles = Section(source,Fighting,4,11,c.Name == "Воин" ? 6 : 4,c.Level)
                .Where(o => !bard || o.Name is "Дуэлянт" or "Сражение двумя оружиями");
            yield return new(Fighting, Styles(c),styles.ToArray());
            if (sheet != null && c.Name == "Воин" && Style(sheet,Technique))
                yield return new(Technique,1,Maneuvers(a,c.Level));
        }
        int n = c.Level;
        if (c.Name == "Следопыт")
        {
            yield return new("Избранный враг",int.Parse(a.ResourceColumns[0].Values[n-1]),
                Named("Аберрации|Великаны|Драконы|Звери|Исчадия|Конструкты|Монстры|Небожители|Нежить|Растения|Слизи|Феи|Элементали|Две гуманоидные расы"));
            yield return new("Исследователь природы",int.Parse(a.ResourceColumns[1].Values[n-1]),
                Named("Арктика|Болота|Горы|Лес|Луга|Побережье|Подземье|Пустыня"));
        }
        if (c.Official is {} sub)
        {
            switch (sub.Name)
            {
                case "Мастер боевых искусств":
                    yield return new("Боевое превосходство",3+2*new[]{7,10,15}.Count(v => v<=n),Maneuvers(a,n));
                    break;
                case "Рунный рыцарь":
                    yield return new("Резчик рун",2+new[]{7,10,15}.Count(v => v<=n),
                        Paragraphs(sub.Blocks,n).Where(o => o.Name.EndsWith(" руна")).ToArray());
                    break;
                case "Мистический лучник":
                    yield return new("Магический выстрел",2+new[]{7,10,15,18}.Count(v => v<=n),
                        Paragraphs(sub.Blocks,n).Where(o => o.Name.EndsWith(" стрела")).ToArray());
                    break;
                case "Путь четырёх стихий":
                    yield return new("Адепт стихий",1+new[]{6,11,17}.Count(v => v<=n),
                        Paragraphs(sub.Blocks.SkipWhile(b => !b.Text.StartsWith("Водяной кнут.")),n)
                            .Where(o => o.Name != "Родство со стихией" && !o.Name.StartsWith("•")).ToArray());
                    break;
                case "Охотник":
                case "Путь тотемного воина":
                    foreach (var (level,title) in sub.Features.Where(k => k.Key<=n))
                    {
                        var section = sub.Blocks.SkipWhile(b => b.Text != title).Skip(1).TakeWhile(b => b.Heading == 0);
                        var options = Paragraphs(section,n).Where(o => sub.Name=="Охотник" ?
                            section.Any(b => b.Text.StartsWith("• "+o.Name+".")) : o.Name is "Волк" or "Орёл" or "Медведь" or "Лось" or "Тигр").ToArray();
                        if (options.Length>1) yield return new(ClassAbilities2014.Label(title),1,options);
                    }
                    break;
                case "Гений": yield return new("Вид гения",1,Named("Дао|Джинн|Ифрит|Марид")); break;
                case "Путь буревестника": yield return new("Аура бури",1,Named("Пустыня|Море|Тундра")); break;
                case "Наследие драконьей крови":
                    yield return new("Драконий предок",1,Named("Белый|Бронзовый|Зелёный|Золотой|Красный|Латунный|Медный|Серебряный|Синий|Чёрный")); break;
            }
        }
        if (c.Name == "Чародей" && c.Level >= 3)
            yield return new("Метамагия", c.Level >= 17 ? 4 : c.Level >= 10 ? 3 : 2,Section(a,"Метамагия",4,10,8,c.Level).ToArray());
        if (c.Name == "Колдун" && c.Level >= 3)
            yield return new("Дар договора",1,Section(a,"ПРЕДМЕТ ДОГОВОРА",4,4,4,c.Level).Select(o => o with { Variant = o.Name == "Договор талисмана" }).ToArray());
        if (c.Name is "Колдун" or "Изобретатель" && c.Level >= 2)
        {
            bool pact = c.Name == "Колдун";
            string title = pact ? "Таинственные воззвания" : "Инфузии изобретателя";
            int count = int.Parse(a.ResourceColumns[0].Values[c.Level-1]);
            yield return new(title,count,Section(a,title,pact ? 3 : 4,100,100,c.Level).ToArray());
        }
    }

    internal static string? Missing(CharacterSheet s,HeroClass c,HeroClass? prior)
    {
        foreach (var group in Groups(c,s))
        {
            int before = prior == null ? 0 : Groups(prior,s).FirstOrDefault(g => g.Title == group.Title)?.Count ?? 0;
            if (group.Title == "Инфузии изобретателя" && Enumerable.Range(0,group.Count)
                .Select(i => s.Get(group.Key(c,i))).Any(name => name.Length > 0 && !group.Options.Any(o => o.Name == name)))
                return "Замените инфузию, недоступную на текущем уровне изобретателя.";
            if (group.Count > before && group.Chosen(s,c).Count() < group.Count)
                return $"{group.Title} · выберите {group.Count}.";
        }
        return null;
    }
}
