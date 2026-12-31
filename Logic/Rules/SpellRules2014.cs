using System.Text.RegularExpressions;

namespace DndEncounters;

// PHB 2014, глава 3. При мультиклассе предел выбора считается для каждого класса отдельно.
internal static class SpellRules2014
{
    internal const string Points = "Единицы чародейства";
    internal static readonly int[] Costs = [2,3,5,6,7];
    internal static int Sorcerer(CharacterSheet s) => s.Classes.Find(c => c.Custom == null && c.Name == "Чародей")?.Level ?? 0;
    internal static void Convert(CharacterSheet s, int rank, bool create, bool pact = false)
    {
        int max = Sorcerer(s), spent = s.Used.GetValueOrDefault(Points);
        if (max < 2 || rank is < 1 or > 9) throw new ArgumentException("Недоступный круг или уровень чародея.");
        if (create)
        {
            if (rank > 5 || max - spent < Costs[rank-1]) throw new ArgumentException("Недостаточно единиц чародейства.");
            s.Used[Points] = spent + Costs[rank-1];
            s.CreatedSlots[rank-1]++;
        }
        else
        {
            var used = pact ? s.UsedPact : s.UsedSlots;
            if (spent == 0 || HeroRules2014.Slots(s,pact)[rank-1] <= used[rank-1]) throw new ArgumentException("Запас полон или ячейка недоступна.");
            used[rank-1]++;
            s.Used[Points] = Math.Max(0, spent-rank);
        }
    }

    internal static bool Prepares(HeroClass c) => c.Custom == null && c.Name is "Паладин" or "Изобретатель" or "Жрец" or "Друид" or "Волшебник";
    internal static bool Book(HeroClass c) => c.Custom == null && c.Name == "Волшебник";
    internal static bool FreeList(HeroClass c) => Prepares(c) && !Book(c);
    internal static bool CanCast(HeroClass c) => c.Magic != ClassMagic.None && (Rank(c) > 0 || Limit(c,true) > 0);
    internal static int Rank(HeroClass c) => Array.FindLastIndex(c.Slots(), n => n > 0) + 1;
    internal static int PreparedLimit(HeroClass c, HeroStats stats) =>
        Prepares(c) && Rank(c) > 0 ? Math.Max(1, (c.Name is "Паладин" or "Изобретатель" ? c.Level/2 : c.Level) + stats.Mod(c.Casting)) : 0;
    internal static int Limit(HeroClass c, bool cantrip)
    {
        var hints = ClassRules2014.SpellHints(c.Profile,c.Magic,c.Level);
        var row = c.Custom?.Levels[c.Level-1];
        var sub = c.Specialization?.Levels[c.Level-1];
        if (cantrip)
        {
            if (sub?.Cantrips is int count) return count;
            if (row?.Cantrips is int custom) return custom;
            return int.TryParse(hints.Cantrips, out int limit) ? limit + (c.Subclass switch { "Круг земли" => 1, "Мистический ловкач" => -1, _ => 0 }) : c.Custom == null ? 0 : int.MaxValue;
        }
        if (Rank(c) == 0) return 0;
        if (Book(c)) return 6 + (c.Level - 1)*2;
        if (FreeList(c)) return int.MaxValue;
        var known = new[]{sub?.Spells,row?.Spells,hints.Spells}.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        return int.TryParse(known,out int n) ? n + (c.Custom == null && c.Subclass == "Коллегия знаний" && c.Level >= 6 ? 2 : 0) : int.MaxValue;
    }

    private static string Key(string value) => value.Split('[')[0].Trim().ToLowerInvariant().Replace('ё','е');
    internal static IEnumerable<string> Granted(CharacterSheet s, HeroClass c)
    {
        if (c.Official is not {} sub) yield break;
        string[] cantrips = c.Subclass switch
        {
            "Мистический ловкач" => ["Волшебная рука"],
            "Домен света" => ["Свет"],
            "Домен упокоения" or "Бессмертный" => ["Уход за умирающим"],
            "Школа Иллюзии" => ["Малая иллюзия"],
            "Коллегия духов" or "Круг звёзд" => ["Указание"],
            "Круг спор" => ["Леденящее прикосновение"],
            "Небожитель" => ["Свет","Священное пламя"],
            "Лунное чародейство" => ["Священное пламя"],
            _ => []
        };
        foreach (var name in cantrips) yield return name;
        if (c.Subclass == "Круг звёзд" && c.Level >= 2) yield return "Направляющий снаряд";
        if (c.Name == "Колдун") yield break;
        var blocks = sub.Blocks;
        for (int i = 1; i < blocks.Length; i++)
        {
            if (blocks[i].Rows is not { Length: > 1 } table || table[0].Length < 2 ||
                !(table[0][1].StartsWith("Заклинан") || table[0][1] == "Полнолуние")) continue;
            if (c.Subclass == "Круг земли" && blocks[i-1].Text != s.Get("Местность круга")) continue;
            foreach (var row in table.Skip(1))
            {
                if (row.Length < 2 || !(int.TryParse(row[0].Split('-')[0], out int level) ? level <= c.Level :
                    c.Subclass == "Божественная душа" && row[0] == s.Get("Склонность"))) continue;
                foreach (Match m in Regex.Matches(string.Join(" ",row.Skip(1)), @"⟦(\d+)\|([^\[⟧]+)"))
                    yield return int.TryParse(m.Groups[1].Value, out var number) && SpellBook2014.ByNumber.TryGetValue(number, out var card)
                        ? card.Name : m.Groups[2].Value.Trim();
            }
        }
    }

    internal static string? FreeCast(CharacterSheet s,HomebrewSpell spell)
    {
        if (spell.Level != 1 || spell.Edition == 2024) return null;
        if (ClassAbilities2014.Level(s,"Круг звёзд") >= 2 && Key(spell.Name) == "направляющий снаряд") return "Звёздная карта";
        if (ClassAbilities2014.Level(s,"Лунное чародейство") < 1) return null;
        var phase = Metamagic2014.Phase(s);
        var lunar = s.Classes.First(c => c.Subclass=="Лунное чародейство" && c.Custom==null);
        var table = lunar.Official?.Blocks.FirstOrDefault(b => b.Rows is {Length:>1} rows && rows[0].Contains(phase))?.Rows;
        if (table == null) return null;
        var name = Regex.Match(table[1][Array.IndexOf(table[0],phase)],@"⟦\d+\|([^\[⟧]+)").Groups[1].Value;
        return Key(name)==Key(spell.Name) ? "Лунное воплощение · "+phase : null;
    }

    private static bool Patron(CharacterSheet s,HeroClass c, HomebrewSpell sp)
    {
        if (c.Name != "Колдун" || c.Official is not {} sub || sp.Level == 0) return false;
        foreach (var block in sub.Blocks)
        {
            if (block.Rows is not { Length: > 1 } t || t[0][0] != "Уровень заклинания") continue;
            int column = c.Subclass == "Гений" ? s.Get("Умения/Колдун/Вид гения/0") switch
                { "Дао" => 2, "Джинн" => 3, "Ифрит" => 4, "Марид" => 5, _ => 1 } : 1;
            foreach (var row in t.Skip(1))
                if (row.Length >= 2 && row[0].Split('-')[0] == sp.Level.ToString() &&
                    Regex.Matches(row[1] + (column > 1 && row.Length > column ? row[column] : ""), @"⟦\d+\|([^\[⟧]+)").Any(m => Key(m.Groups[1].Value) == Key(sp.Name))) return true;
        }
        return false;
    }

    private static bool OtherSchool(HeroClass c, HomebrewSpell sp) => sp.Level > 0 && c.Custom == null && c.Subclass switch
    {
        "Мистический рыцарь" => sp.School is not ("Воплощение" or "Ограждение"),
        "Мистический ловкач" => sp.School is not ("Иллюзия" or "Очарование"),
        _ => false
    };
    internal static int OpenSchools(HeroClass c) => new[] { 3, 8, 14, 20 }.Count(level => c.Level >= level);

    internal static bool Automatic(CharacterSheet s, HomebrewSpell sp) =>
        s.Classes.Any(c => Granted(s,c).Any(x => Key(x) == Key(sp.Name)));

    internal static void Sync(CharacterSheet s, IEnumerable<HomebrewSpell> library)
    {
        var grants = s.Classes.SelectMany(c => Granted(s,c).Select(n => (Owner:c,Name:Key(n)))).ToList();
        foreach (var sp in s.Spells.Where(sp => s.AutomaticSpells.Contains(sp.Id) && grants.All(g => g.Name != Key(sp.Name))).ToArray())
            Forget(s,sp);
        foreach (var g in grants)
        {
            var existing = s.Spells.Find(x => Key(x.Name) == g.Name);
            if (existing != null) continue;
            var choices = library.Where(x => x.Edition != 2024 && Key(x.Name) == g.Name).Take(2).ToArray();
            if (choices.Length != 1) continue;
            Learn(s,g.Owner,choices[0]);
            s.AutomaticSpells.Add(choices[0].Id);
        }
    }

    // Магические тайны барда входят в число известных заклинаний, у Коллегии знаний есть ещё две.
    private static IEnumerable<int> Secrets(HeroClass c)
    {
        if (c.Name != "Бард" || c.Custom != null) yield break;
        foreach (var level in new[] {6,10,14,18})
        {
            if (level > c.Level || level == 6 && c.Subclass != "Коллегия знаний") continue;
            yield return level / 2;
            yield return level / 2;
        }
    }

    private static bool BardList(HomebrewSpell sp) => sp.Classes.Split(',',StringSplitOptions.TrimEntries)
        .Any(label => label == "Бард" || label.StartsWith("Бард — "));
    private static bool FitsSecrets(HeroClass c, IEnumerable<HomebrewSpell> spells)
    {
        var ranks = Secrets(c).OrderDescending().ToArray();
        var other = spells.Where(x => !BardList(x)).OrderByDescending(x => x.Level).ToList();
        return other.Count <= ranks.Length && other.Select((sp,i) => sp.Level <= ranks[i]).All(x => x);
    }
    private static int SelectionLimit(CharacterSheet s,HeroClass c, List<HomebrewSpell> spells, bool cantrip)
    {
        int cap = cantrip && Progression2014.Cantrips(s,c) != null ? 2 : Limit(c,cantrip);
        if (!Secrets(c).Any()) return cap;
        int extra = spells.Count(sp => sp.Level == 0 && !BardList(sp));
        return cantrip ? cap + extra : cap - extra;
    }

    internal static IEnumerable<HeroClass> Eligible(CharacterSheet s, HomebrewSpell sp)
    {
        if (sp.Edition == 2024) yield break;
        var labels = sp.Classes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Key).ToHashSet();
        foreach (var c in s.Classes)
        {
            if (sp.Level == 0 && Progression2014.Cantrips(s,c) is {} source && labels.Contains(Key(source))) { yield return c; continue; }
            if (c.Magic == ClassMagic.None || sp.Level > Rank(c) || Limit(c, sp.Level == 0) == 0) continue;
            if (labels.Contains(Key(c.Name)) || c.Subclass != "" &&
                (labels.Contains(Key(c.Subclass)) || labels.Contains(Key($"{c.Name} — {c.Subclass}"))) ||
                c.Magic == ClassMagic.Third && labels.Contains("волшебник") ||
                c.Subclass == "Божественная душа" && labels.Contains("жрец") || Patron(s,c,sp) ||
                labels.Count > 0 && Secrets(c).Any(rank => rank >= sp.Level)) yield return c;
        }
    }
    internal static HeroClass? Owner(CharacterSheet s, HomebrewSpell sp) =>
        s.SpellClasses.TryGetValue(sp.Id, out string? name) ?
            (s.AutomaticSpells.Contains(sp.Id) ? s.Classes.Find(c => c.Name == name) : Eligible(s,sp).FirstOrDefault(c => c.Name == name))
            : Eligible(s,sp).FirstOrDefault();

    internal static List<HomebrewSpell> Chosen(CharacterSheet s, HeroClass c) =>
        s.Spells.Where(sp => Owner(s,sp) == c && !Automatic(s,sp)).ToList();

    internal static bool CanLearn(CharacterSheet s, HeroClass c, HomebrewSpell sp)
    {
        if (s.Spells.Any(x => x.Id == sp.Id) || !Eligible(s,sp).Contains(c)) return false;
        var chosen = Chosen(s,c);
        if (OtherSchool(c,sp) && chosen.Count(x => OtherSchool(c,x)) >= OpenSchools(c)) return false;
        chosen.Add(sp);
        if (Secrets(c).Any() && !FitsSecrets(c,chosen)) return false;
        return chosen.Count(x => x.Level == 0) <= SelectionLimit(s,c,chosen,true) &&
            chosen.Count(x => x.Level > 0) <= SelectionLimit(s,c,chosen,false);
    }

    internal static void Learn(CharacterSheet s, HeroClass c, HomebrewSpell sp)
    {
        s.Spells.Add(sp);
        s.SpellClasses[sp.Id] = c.Name;
    }
    internal static void Forget(CharacterSheet s, HomebrewSpell sp)
    {
        s.Spells.Remove(sp);
        s.Prepared.Remove(sp.Id);
        s.SpellClasses.Remove(sp.Id);
        s.AutomaticSpells.Remove(sp.Id);
    }

    internal static bool Ready(CharacterSheet s, HomebrewSpell sp) =>
        Automatic(s,sp) || (Owner(s,sp) is {} c ? sp.Level == 0 || !Prepares(c) || s.Prepared.Contains(sp.Id)
            : !s.SpellClasses.ContainsKey(sp.Id));

    internal static bool CanPrepare(CharacterSheet s, HeroClass c, HeroStats stats) =>
        Chosen(s,c).Count(x => x.Level > 0 && s.Prepared.Contains(x.Id)) < PreparedLimit(c,stats);

    internal static string Summary(CharacterSheet s, HeroClass c, HeroStats stats)
    {
        var spells = Chosen(s,c);
        string Count(bool cantrip) => $"{spells.Count(x => (x.Level == 0) == cantrip)}/{(SelectionLimit(s,c,spells,cantrip) == int.MaxValue ? "—" : SelectionLimit(s,c,spells,cantrip))}";
        return $"{c.Name}  ·  заговоры {Count(true)}" + (FreeList(c) ? "" : $"  ·  {(Book(c) ? "в книге" : "известно")} {Count(false)}") +
            (Secrets(c).Any() ? $"  ·  магические тайны вне списка {spells.Count(x => !BardList(x))}/{Secrets(c).Count()}" : "") +
            (Prepares(c) ? $"  ·  подготовлено {spells.Count(sp => sp.Level > 0 && s.Prepared.Contains(sp.Id))}/{PreparedLimit(c,stats)}" : "");
    }

    internal static string? Validate(CharacterSheet s, CharacterSheet? original)
    {
        if (s.Spells.FirstOrDefault(sp => s.SpellClasses.ContainsKey(sp.Id) && !Automatic(s,sp) && Owner(s,sp) == null) is {} missing)
            return $"{missing.Name} · заклинание больше недоступно. Уберите его в разделе «Магия» или верните нужный класс.";
        var stats = new HeroStats(s);
        foreach (var c in s.Classes.Where(c => c.Magic != ClassMagic.None))
        {
            var chosen = Chosen(s,c);
            var prior = original?.Classes.Find(p => p.Name == c.Name);
            var before = prior == null ? [] : Chosen(original!, prior);
            if (chosen.Count(sp => OtherSchool(c,sp)) > Math.Max(OpenSchools(c),before.Count(sp => OtherSchool(c,sp))))
                return $"{c.Name} · превышен лимит заклинаний из других школ.";
            foreach (var cantrip in new[] {true,false})
            {
                var old = before.Where(x => (x.Level == 0) == cantrip).ToList();
                var current = chosen.Where(x => (x.Level == 0) == cantrip).ToList();
                if (current.Count > Math.Max(old.Count, SelectionLimit(s,c,chosen,cantrip))) return $"{c.Name} · превышен лимит заклинаний.";
                if (prior == null || !cantrip && Prepares(c)) continue;
                int changes = Math.Max(0,c.Level-prior.Level);
                int allowed = cantrip && c.Name != "Изобретатель" ? 0 : changes;
                if (old.Count(x => current.All(y => x.Id != y.Id) && !Automatic(s,x)) > allowed && c.Level >= prior.Level)
                    return $"{c.Name} · доступно замен {(cantrip ? "заговоров" : "заклинаний")} при повышении уровня — {allowed}.";
            }
            if (Prepares(c) && chosen.Count(sp => sp.Level > 0 && s.Prepared.Contains(sp.Id)) > PreparedLimit(c,stats))
                return $"{c.Name} · превышен лимит подготовки.";
        }
        return null;
    }
}
