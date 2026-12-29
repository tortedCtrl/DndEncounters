namespace DndEncounters;

internal static class Training2014
{
    internal static string Short(string key) => key switch
    {
        "Сила" => "СИЛ", "Ловкость" => "ЛОВ", "Телосложение" => "ТЕЛ",
        "Интеллект" => "ИНТ", "Мудрость" => "МДР", "Харизма" => "ХАР", _ => key
    };
    internal static string SkillLabel(string name) => $"{name} ({Short(MonsterRules.SkillAbilities[name])})";

    internal record Choice(string Source, string[] Names, int Count);
    internal static IEnumerable<Choice> Choices(CharacterSheet s)
    {
        var all = MonsterRules.SkillAbilities.Keys.ToArray();
        foreach (var c in s.Classes)
        {
            bool first = c == s.Classes[0];
            string text = (c.Custom?.Skills ?? c.Article!.Skills).Replace("Расследование", "Анализ");
            var names = c.Custom == null && c.Name == "Бард" || text.StartsWith("Любые") ? all :
                all.Where(n => text.Contains(n, StringComparison.OrdinalIgnoreCase)).ToArray();
            int count = !first ? (c.Custom == null && c.Name is "Плут" or "Бард" or "Следопыт" ? 1 : 0)
                : c.Custom != null ? names.Length : c.Name switch { "Плут" => 4, "Бард" or "Следопыт" => 3, _ => 2 };
            if (count > 0) yield return new(c.Name, names, count);
            if (c.Custom == null && c.Name == "Бард" && c.Subclass == "Коллегия знаний" && c.Level >= 3)
                yield return new(c.Subclass, all, 3);
            if (c.Custom == null && c.Subclass == "Странник фей")
                yield return new(c.Subclass, ["Выступление","Обман","Убеждение"],1);
            if (c.Custom == null && c.Subclass == "Самурай")
                yield return new(c.Subclass, ["Выступление","История","Проницательность","Убеждение"],1);
            if (c.Custom == null && c.Subclass == "Кавалерист")
                yield return new(c.Subclass, ["Выступление","История","Проницательность","Убеждение","Уход за животными"],1);
            if (c.Custom == null && c.Subclass == "Мистический лучник")
                yield return new(c.Subclass, ["Магия","Природа"],1);
            if (c.Custom == null && c.Subclass == "Домен мира")
                yield return new(c.Subclass, ["Проницательность","Выступление","Убеждение"], 1);
            if (c.Custom == null && c.Subclass == "Домен порядка")
                yield return new(c.Subclass, ["Запугивание","Убеждение"], 1);
            if (c.Custom == null && c.Name == "Жрец" && c.Subclass == "Домен природы")
                yield return new(c.Subclass, ["Уход за животными","Природа","Выживание"], 1);
        }
    }

    // Переставляем уже выбранные навыки между совместимыми источниками при мультиклассе.
    internal static bool Fits(CharacterSheet s, IEnumerable<string> selected)
    {
        var slots = Choices(s).SelectMany(x => Enumerable.Repeat(x.Names, x.Count)).ToArray();
        var taken = new string?[slots.Length];
        bool Assign(string name, HashSet<int> seen)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Contains(name) || !seen.Add(i)) continue;
                if (taken[i] is { } previous && !Assign(previous, seen)) continue;
                taken[i] = name;
                return true;
            }
            return false;
        }
        return selected.All(name => Assign(name, []));
    }

    internal static int Expertise(CharacterSheet s) => s.Classes.Where(c => c.Custom == null).Sum(c => c.Name switch
    {
        "Плут" => c.Level >= 6 ? 4 : 2,
        "Бард" => c.Level >= 10 ? 4 : c.Level >= 3 ? 2 : 0,
        _ => 0
    });

    internal static bool RaceFeat(CharacterSheet s) => s.Race?.Edition == 2014 &&
        (s.Race.Name == "Своё происхождение" || s.Race.Name == "Человек" && s.Get("Подраса") == "Альтернативные особенности людей");
    internal static int FeatSlots(CharacterSheet s) => (RaceFeat(s) ? 1 : 0) +
        s.Classes.Sum(c => Enumerable.Range(1, c.Level).Count(n => c.Profile.ImprovesAt(n) &&
            s.Get($"Повышение/{c.Name}/{n}") != "Характеристики"));
    internal static bool Granted(CharacterSheet s, HomebrewFeat f) =>
        s.Background?.GrantedFeat == f.Id || s.Background?.FeatChoices.Contains(f.Id) == true && s.Get("Выбор черты предыстории") == f.Name;
    internal static int Taken(CharacterSheet s) => s.Feats.Count(f => !Granted(s,f));

    internal static void Normalize(CharacterSheet s)
    {
        var stats = new HeroStats(s);
        var selected = new HashSet<string>();
        foreach (var name in s.Skills.Where(n => !stats.FixedTraining(n)))
            if (Fits(s, selected.Append(name))) selected.Add(name);
        s.Skills = selected;
        s.Saves.Clear();
        s.Expertise = s.Expertise.Where(n => n == "Воровские инструменты" ?
            s.Classes.Any(c => c.Name == "Плут" && c.Custom == null) :
            MonsterRules.SkillAbilities.ContainsKey(n) && (selected.Contains(n) || stats.FixedTraining(n)) && !stats.FixedExpertise(n))
            .Take(Expertise(s)).ToHashSet();
    }
}
