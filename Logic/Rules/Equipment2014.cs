using System.Text.Json;
using System.Text.RegularExpressions;

namespace DndEncounters;

internal static class Equipment2014
{
    private sealed record Catalog(HomebrewEquipment[] Items, Dictionary<Guid, string[]> Backgrounds);
    private static readonly Catalog Book = Load();
    internal static IReadOnlyList<HomebrewEquipment> Items => Book.Items;

    private static Catalog Load()
    {
        using var stream = typeof(Equipment2014).Assembly.GetManifestResourceStream("Equipment2014.json")!;
        return JsonSerializer.Deserialize<Catalog>(stream)!;
    }

    internal static string Description(HomebrewItem item)
    {
        string text = item.DisplayDescription();
        if (item is not (HomebrewEquipment { Edition:2014 } or HomebrewMagicItem { Edition:2014 }) || !text.Contains(" | ") || TextTable.Find(text).Any()) return text;
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var result = new List<string>();
        for (int i=0;i<lines.Length;)
        {
            if (!lines[i].Contains(" | ")) { result.Add(lines[i++]); continue; }
            var table = new List<string[]>();
            while (i<lines.Length && lines[i].Contains(" | ")) table.Add(lines[i++].Split(" | "));
            result.Add(table.Count >= 2 && table.All(r => r.Length == table[0].Length) ? TextTable.Format(table) :
                string.Join("\n",table.Select(r => string.Join(" | ",r))));
        }
        return string.Join("\n",result);
    }

    internal static bool Tool(HomebrewEquipment item) =>
        item.Tool || item.Category is "Инструменты" or "Музыкальный инструмент";

    internal static string Requirement(HomebrewEquipment item) =>
        string.IsNullOrWhiteSpace(item.RequiredProficiency) && Tool(item) ? item.Name : item.RequiredProficiency;

    private static string Key(string value) => value.Trim().TrimEnd('.').ToLowerInvariant().Replace('ё', 'е') switch
    {
        "легкие доспехи" => "легкий доспех", "средние доспехи" => "средний доспех",
        "тяжелые доспехи" => "тяжелый доспех", "щиты" => "щит",
        "арбалет, ручной" => "ручной арбалет", "арбалет, легкий" => "легкий арбалет",
        "арбалет, тяжелый" => "тяжелый арбалет", "инструменты травника" => "набор травника",
        var other => other
    };

    private static IEnumerable<string> Tokens(string? list) =>
        Regex.Split(list ?? "", @"[,;\n]|\s+и\s+", RegexOptions.IgnoreCase).Select(Key);

    internal static string ClassGrants(HeroClass c, bool first)
    {
        if (c.Custom is { } custom)
            return first ? $"{custom.Armor};{custom.Weapons};{custom.Tools}" : custom.Multiclass;
        const string light = "Лёгкий доспех;";
        const string medium = light + "Средний доспех;Щит;";
        const string simple = "Простое оружие;";
        const string weapons = simple + "Воинское оружие;";
        if (!first) return c.Name switch
        {
            "Воин" or "Паладин" or "Следопыт" => medium + weapons,
            "Варвар" => "Щит;" + weapons,
            "Жрец" or "Друид" => medium,
            "Изобретатель" => medium + "Воровские инструменты;Инструменты ремонтника",
            "Плут" => light + "Воровские инструменты",
            "Бард" => light, "Колдун" => light + simple,
            "Монах" => simple + "Короткий меч", _ => ""
        };
        return c.Name switch
        {
            "Воин" or "Паладин" => medium + weapons + "Тяжёлый доспех",
            "Варвар" or "Следопыт" => medium + weapons,
            "Бард" or "Плут" => light + simple + "Ручной арбалет;Рапира;Короткий меч;Длинный меч;" +
                (c.Name == "Плут" ? "Воровские инструменты" : ""),
            "Жрец" => medium + simple,
            "Изобретатель" => medium + simple + "Воровские инструменты;Инструменты ремонтника",
            "Монах" => simple + "Короткий меч",
            "Колдун" => light + simple,
            "Друид" => medium + "Дубинка;Кинжал;Дротик;Копьё;Метательное копьё;Булава;Боевой посох;Скимитар;Серп;Праща;Набор травника",
            "Чародей" or "Волшебник" => "Кинжал;Дротик;Праща;Боевой посох;Лёгкий арбалет",
            _ => ""
        };
    }

    internal static string SubclassGrants(HeroClass c) => c.Custom != null ? "" : c.Subclass switch
    {
        "Домен бури" or "Домен войны" or "Домен сумерек" => "Тяжёлый доспех;Воинское оружие",
        "Домен жизни" or "Домен природы" or "Домен порядка" => "Тяжёлый доспех",
        "Бронник" => "Тяжёлый доспех;Инструменты кузнеца",
        "Алхимик" => "Инструменты алхимика",
        "Артиллерист" => "Инструменты резчика по дереву",
        "Рунный рыцарь" => "Инструменты кузнеца",
        "Путь милосердия" => "Набор травника",
        "Путь пьяного мастера" => "Инструменты пивовара",
        "Песнь клинка" => "Лёгкий доспех",
        "Домен кузни" => "Тяжёлый доспех;Инструменты кузнеца",
        "Домен смерти" => "Воинское оружие",
        "Боевой кузнец" => "Воинское оружие;Инструменты кузнеца",
        "Коллегия доблести" or "Ведьмовской клинок" => "Средний доспех;Щит;Воинское оружие",
        "Коллегия мечей" => "Средний доспех;Скимитар",
        "Убийца" => "Набор для грима;Инструменты отравителя",
        _ => ""
    };

    internal static IEnumerable<(string Key, string Label, string[] Names)> ToolChoices(CharacterSheet s)
    {
        var instruments = Items.Where(i => i.Category == "Музыкальный инструмент").Select(i => i.Name).ToArray();
        var artisan = Items.Where(i => i.Name.StartsWith("Инструменты ") &&
            i.Name is not ("Инструменты навигатора" or "Инструменты отравителя")).Select(i => i.Name).ToArray();
        foreach (var c in s.Classes.Where(c => c.Custom == null))
        {
            if (c.Name == "Бард")
                for (int i = 1; i <= (c == s.Classes[0] ? 3 : 1); i++)
                    yield return ($"Бард/инструмент/{i}", $"Бард · музыкальный инструмент {i}", instruments);
            if (c == s.Classes[0] && c.Name is "Монах" or "Изобретатель")
                yield return ($"{c.Name}/инструмент", $"{c.Name} · инструмент", c.Name == "Монах" ?
                    [.. artisan, .. instruments] : artisan.Where(n => n != "Инструменты ремонтника").ToArray());
        }
        if (s.Background is not {} b) yield break;
        var tools = Key(b.Tools);
        if (tools.Contains("игров") && tools.Contains("набор"))
            yield return ($"{b.Id}/игра", $"{b.Name} · игровой набор", ["Кости","Карты","Драконьи шахматы","Ставка трёх драконов"]);
        if (tools.Contains("ремесл")) yield return ($"{b.Id}/ремесло", $"{b.Name} · ремесло", artisan);
        if (tools.Contains("музыкальн")) yield return ($"{b.Id}/музыка", $"{b.Name} · музыкальный инструмент", instruments);
    }

    internal static string TrainingKey(HomebrewEquipment item) => "Владение предметом/" + Key(item.Name);
    internal static string[] Modes(HomebrewEquipment item) => Tool(item)
        ? ["По листу", "Владение", "Компетентность"] : ["По листу", "Владение"];

    internal static string RacialGrants(CharacterSheet sheet) => (sheet.Race?.Edition, sheet.Race?.Name, sheet.Get("Подраса")) switch
    {
        (2014, "Дварф", "Горный") => "Боевой топор;Ручной топор;Лёгкий молот;Боевой молот;Лёгкий доспех;Средний доспех",
        (2014, "Дварф", "Холмовой" or "Дуэргар (MTF)" or "Метка опеки (RLW)") => "Боевой топор;Ручной топор;Лёгкий молот;Боевой молот",
        (2014, "Эльф", "Высший эльф" or "Лесной эльф") => "Длинный меч;Короткий меч;Длинный лук;Короткий лук",
        (2014, "Эльф", "Тёмный эльф (дроу)") => "Рапира;Короткий меч;Ручной арбалет",
        (2014, "Эльф", "Морской эльф (MTF)") => "Копьё;Трезубец;Лёгкий арбалет;Сеть",
        _ => ""
    };

    internal static int Rank(CharacterSheet sheet, HomebrewEquipment item)
    {
        string need = Key(Requirement(item)), name = Key(item.Name);
        if (need == "") return 0;
        bool Match(string token) => token == need || token == name ||
            token == "все доспехи" && need.EndsWith("доспех") ||
            token == "особое оружие" && item.Category.StartsWith("Особое ") && item.Category.Contains("оружие") ||
            token == "все оружие" && need.EndsWith("оружие");
        if (item.Name is "Длинный лук" or "Короткий лук" &&
            sheet.Gear.Any(g=>g.Magic?.BowDamage>0 && MagicItems2014.Active(g))) return 1;
        bool tool = Tool(item);
        string choice = sheet.Get(TrainingKey(item));
        bool expert = tool && (sheet.Expertise.Contains(item.Name) || choice == "Компетентность" || Tokens(sheet.Get("Компетентность в инструментах")).Any(Match));
        var effects = new CharacterOrigin?[] { sheet.Race, sheet.Background }.Concat(sheet.Feats)
            .SelectMany(x => x?.PermanentEffects?.Effects ?? []).Concat(sheet.Active.SelectMany(p => p.Effects))
            .Where(e => e.Parameter is SelfParameter.WeaponProficiency or SelfParameter.ToolProficiency or SelfParameter.ArmorProficiency)
            .Select(e => e.Choice ?? "");
        var grants = sheet.Classes.Select((c,i) => ClassGrants(c, i == 0)).Concat(effects)
            .Concat(sheet.Classes.Select(SubclassGrants))
            .Concat([RacialGrants(sheet), sheet.Get("Оружие"), sheet.Get("Доспехи"), sheet.Get("Инструменты"), sheet.Get("Другие владения"),
                sheet.Background?.Tools ?? ""]);
        if (expert) return 2;
        bool trained = choice == "Владение" || tool && ToolChoices(sheet).Any(t => Match(Key(sheet.Get(t.Key)))) ||
            sheet.Get("Оружие").Split(';',StringSplitOptions.TrimEntries).Any(x => Match(Key(x))) || grants.SelectMany(Tokens).Any(Match) || sheet.Feats.Any(f => f.Edition == 2014 && f.Name switch
        {
            "Знаток лёгких доспехов" => need == "легкий доспех",
            "Знаток средних доспехов" => need is "средний доспех" or "щит",
            "Знаток тяжёлых доспехов" => need == "тяжелый доспех",
            "Отравитель" => name == "инструменты отравителя",
            "Шеф-повар" => name == "инструменты повара",
            _ => false
        });
        if (!trained) return 0;
        return tool && sheet.Classes.Any(c => c.Custom == null && c.Name == "Изобретатель" && c.Level >= 6) ? 2 : 1;
    }

    internal static HomebrewEquipment? Base(HomebrewItem item) => item as HomebrewEquipment ??
        (item.BaseItem.Length == 0 ? null : Items.FirstOrDefault(e => e.Name.Equals(item.BaseItem.Trim(),StringComparison.OrdinalIgnoreCase)));
    internal static bool CanUse(CharacterSheet sheet, HomebrewItem item) =>
        item is HomebrewMagicItem { Edition:2014, Number:259 } || Base(item) is not {} e || Requirement(e) == "" || Rank(sheet, e) > 0;

    internal static int ToolBonus(CharacterSheet sheet, HeroStats stats, HomebrewEquipment item, string ability)
    {
        int rank = Rank(sheet, item);
        if (!Tool(item) || rank == 0) throw new ArgumentException("Нужно владение инструментом.");
        return stats.ToolCheck(ability) + rank * stats.Mastery;
    }

    internal static string Consume(CharacterSheet sheet, Gear gear, SheetAutomation auto)
    {
        if (!sheet.Gear.Contains(gear) || gear.Quantity < 1 || gear.Equipment is not { Category: "Расходный материал" } item ||
            !CanUse(sheet, item)) throw new ArgumentException("Предмет недоступен.");
        string result = item.Name;
        if (item.Roll is { Kind: SpellRollKind.Healing } healing)
        {
            if (sheet.Failures >= 3) throw new ArgumentException("Лечение недоступно после трёх провалов спасбросков от смерти.");
            var roll = healing.Roll();
            result += $" · {healing.Label()} · выпало {string.Join(", ", roll.Dice)} · итог {roll.Total}";
            if (auto.Effects)
            {
                var stats = new HeroStats(sheet);
                sheet.Current ??= stats.Maximum;
                stats.ChangeHealth((int)Math.Min(int.MaxValue, Math.Max(0, roll.Total)), false);
                result += $" · хиты {sheet.Current}/{stats.Maximum}";
            }
            else result += " · лечение вручную";
        }
        else result += " · примените эффект по описанию";
        if (!auto.ItemCharges) return result + " · расход вручную";
        if (--gear.Quantity == 0) sheet.Gear.Remove(gear);
        return result + $" · осталось {gear.Quantity}";
    }

    internal static IEnumerable<HomebrewEquipment> StartingOptions(string description)
    {
        string line = Key(description);
        foreach (var e in Items)
        {
            string name = Key(e.Name.Split('(')[0]);
            if (line.Contains(name) || name.StartsWith("одежда, ") && line.Contains("одежд") && line.Contains(name[8..^2]) ||
                name == "кошель" && line.Contains("кошел") ||
                name == "чернила" && line.Contains("чернил") || name == "горшок, железный" && line.Contains("горшок") ||
                name == "одежда, костюм" && line.Contains("костюм") ||
                name == "карты" && line.Contains("колод") || name == "кости" && line.Contains("игровых кост") ||
                line.Contains("музыкальн") && e.Category == "Музыкальный инструмент" ||
                line.Contains("ремеслен") && name.StartsWith("инструменты ") ||
                line.Contains("священный символ") && name is "амулет" or "реликварий" or "эмблема" ||
                line.Contains("игровой набор") && name is "карты" or "кости" or "драконьи шахматы" or "ставка трех драконов")
                yield return e;
        }
    }

    internal static (string Currency, int Amount)? Purse(string line)
    {
        var match = System.Text.RegularExpressions.Regex.Match(line.Trim(),
            @"(?i)^(?:(?:поясной|кожаный) )?кошел[ьёе]к?(?: с (?:остатком вашего жалования \()?|, содержащий )(\d+) (мм|см|эм|зм|пм)\b");
        return match.Success && int.TryParse(match.Groups[1].Value, out var amount)
            ? (match.Groups[2].Value.ToUpperInvariant(), amount) : null;
    }

    internal static IEnumerable<string> BackgroundItems(HomebrewBackground background)
    {
        if (background.Edition != 2014 || background.Source == null) return [];
        var original = OriginCatalog.Books.Backgrounds.FirstOrDefault(b => b.Id == background.Id);
        if (original?.Equipment == background.Equipment && Book.Backgrounds.TryGetValue(background.Id, out var names)) return names;
        return [background.Equipment];
    }
}
