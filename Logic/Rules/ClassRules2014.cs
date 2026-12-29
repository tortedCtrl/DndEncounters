namespace DndEncounters;

public enum ClassMagic { None, Full, Half, Third, Pact, Artificer }

internal sealed record ClassProfile(string Name, int HitDie, ClassMagic Magic, int[] SubclassLevels,
    string CastingAbility = "", int[]? ExtraImprovements = null)
{
    public bool ImprovesAt(int level) => level is 4 or 8 or 12 or 16 or 19 || ExtraImprovements?.Contains(level) == true;
}

// Ориентиры одного класса, без мультиклассирования.
// https://www.dndbeyond.com/sources/dnd/basic-rules-2014/classes
// PHB 2014, таблицы заклинаний мистического рыцаря и мистического ловкача.
internal static class ClassRules2014
{
    public static readonly ClassProfile[] Profiles =
    [
        new("Свой класс", 0, ClassMagic.None, []),
        .. ClassCatalog.Articles.Select(a => a.Profile)
    ];

    // Количество ячеек каждого круга от 1-го до старшего, нулевой индекс — без ячеек.
    private static readonly string[] FullSlots =
    [
        "", "2", "3", "42", "43", "432", "433", "4331", "4332", "43331", "43332",
        "433321", "433321", "4333211", "4333211", "43332111", "43332111",
        "433321111", "433331111", "433332111", "433332211"
    ];

    public static int[] Slots(ClassMagic magic, int level)
    {
        if (level is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(level));
        var slots = new int[9];
        if (magic == ClassMagic.Pact)
        {
            slots[Math.Min(4, (level - 1) / 2)] = level switch { 1 => 1, <= 10 => 2, <= 16 => 3, _ => 4 };
            return slots;
        }
        var index = magic switch
        {
            ClassMagic.Full => level,
            ClassMagic.Half when level >= 2 => (level + 1) / 2,
            ClassMagic.Artificer => (level + 1) / 2,
            ClassMagic.Third when level >= 3 => (level + 2) / 3,
            _ => 0
        };
        var row = FullSlots[index];
        for (var i = 0; i < row.Length; i++) slots[i] = row[i] - '0';
        return slots;
    }

    public static int Proficiency(int level) => 2 + (level - 1) / 4;

    private static readonly int[] BardSpells = [4, 5, 6, 7, 8, 9, 10, 11, 12, 14, 15, 15, 16, 18, 19, 19, 20, 22, 22, 22];
    private static readonly int[] ThirdSpells = [0, 0, 3, 4, 4, 4, 5, 6, 6, 7, 8, 8, 9, 10, 10, 11, 11, 11, 12, 13];

    public static (string? Cantrips, string? Spells) SpellHints(ClassProfile profile, ClassMagic magic, int level)
    {
        if (magic == ClassMagic.Third && level >= 3 && profile.Name is "Воин" or "Плут")
            return (((profile.Name == "Плут" ? 3 : 2) + (level >= 10 ? 1 : 0)).ToString(), ThirdSpells[level - 1].ToString());
        if (magic != profile.Magic || magic == ClassMagic.None) return (null, null);
        var extra = level < 4 ? 0 : level < 10 ? 1 : 2;
        return profile.Name switch
        {
            "Бард" => ((2 + extra).ToString(), BardSpells[level - 1].ToString()),
            "Чародей" => ((4 + extra).ToString(), (level <= 10 ? level + 1 : 12 + (Math.Min(17, level) - 11) / 2).ToString()),
            "Колдун" => ((2 + extra).ToString(), (level <= 9 ? level + 1 : 10 + (level - 9) / 2).ToString()),
            "Следопыт" when level >= 2 => ("0", ((level + 1) / 2 + 1).ToString()),
            "Паладин" when level >= 2 => ("0", $"{level / 2} + мод. Хар. (мин. 1)"),
            "Изобретатель" => (level < 10 ? "2" : level < 14 ? "3" : "4", $"{level / 2} + мод. Инт. (мин. 1)"),
            "Волшебник" => ((3 + extra).ToString(), $"{level} + мод. Инт. (мин. 1)"),
            "Жрец" => ((3 + extra).ToString(), $"{level} + мод. Мдр. (мин. 1)"),
            "Друид" => ((2 + extra).ToString(), $"{level} + мод. Мдр. (мин. 1)"),
            _ => (null, null)
        };
    }

    public static string Hint(ClassProfile profile, int level, ClassMagic? magic = null)
    {
        var hints = new List<string>();
        if (profile.SubclassLevels.Contains(level))
            hints.Add(profile.SubclassLevels[0] == level ? "Выбор подкласса и первые умения" : "Умение подкласса");
        if (profile.ImprovesAt(level)) hints.Add("Повышение характеристик или черта (если разрешены)");
        if (level is 5 or 9 or 13 or 17) hints.Add("Бонус мастерства +1");
        var progression = magic ?? profile.Magic;
        var rank = Array.FindLastIndex(Slots(progression, level), n => n > 0) + 1;
        if (rank > 0 && (level == 1 || Slots(progression, level - 1)[rank - 1] == 0))
            hints.Add($"Открывается {rank}-й круг заклинаний");
        var article = ClassCatalog.Articles.FirstOrDefault(a => a.Profile.Name == profile.Name);
        if (article != null)
        {
            if (article.Features.TryGetValue(level, out var features))
                hints.AddRange(features.Select(f => f.Optional ? $"{f.Name} (опция TCE)" : f.Name));
            foreach (var column in article.ResourceColumns)
            {
                var value = column.Values[level - 1];
                if (value != "—") hints.Add($"{column.Title} — {value}");
            }
        }
        if (hints.Count == 0) hints.Add("Проверьте новые умения и рост ресурсов класса");
        return string.Join(" · ", hints);
    }
}
