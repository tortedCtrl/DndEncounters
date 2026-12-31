using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

internal static class SpellBook2014
{
    internal static readonly IReadOnlyList<HomebrewSpell> Cards = Load();
    internal static readonly IReadOnlyDictionary<int, HomebrewSpell> ByNumber = Cards.ToDictionary(x => x.BookId);

    private static HomebrewSpell[] Load()
    {
        var assembly = typeof(SpellBook2014).Assembly;
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("SpellCards2014.", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<HomebrewSpell>(stream, options)
                    ?? throw new JsonException($"Пустая карточка заклинания {name}");
            })
            .OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.Ordinal).ToArray();
    }

    internal static int Modifier(CharacterSheet sheet, HomebrewSpell spell, HeroStats stats)
    {
        var owner = SpellRules2014.Owner(sheet, spell);
        return owner?.Casting is { Length: > 0 } ability ? stats.Mod(ability) : 0;
    }

    internal static string Preview(CharacterSheet sheet, HomebrewSpell spell, HeroStats stats, int rank, int? fixedDc = null)
    {
        int baseBonus = stats.Mastery + Modifier(sheet, spell, stats);
        var lines = new List<string>();
        if (spell.AttackOrSave.Contains("атака заклинанием"))
            lines.Add($"Атака · к20 {stats.Value(SelfParameter.SpellAttack, baseBonus):+0;-0;0}");
        if (spell.AttackOrSave.Contains("Спасбросок"))
            lines.Add($"{spell.AttackOrSave.Split("Спасбросок").Last().Trim(' ', '—')} · СЛ {fixedDc ?? stats.Value(SelfParameter.SpellSaveDc, 8 + baseBonus)}");
        foreach (var entry in spell.Measures) lines.Add($"{entry.Key} · {entry.Value}");
        if (spell.BookId is 132 or 301) lines.Add($"Автоматически до {rank} круга");
        if (spell.BookId == 459) lines.Add($"Урон второй цели · модификатор {Modifier(sheet,spell,stats):+0;-0;0}");
        if (spell.BookId == 60) lines.Add($"Базовый КД · {13 + stats.Mod("Ловкость")}");
        if (spell.BookId == 98) lines.Add($"Запас хитов · {5 + 2 * (rank - 1)}к8");
        if (spell.BookId == 306) lines.Add($"Запас хитов · {6 + 2 * (rank - 1)}к10");
        if (spell.BookId == 49) lines.Add($"Дробящий урон · {rank - 2}к8 и холод · 4к6");
        if (spell.BookId == 464) lines.Add($"Дополнительный урон · {rank}к6");
        return string.Join("\n", lines);
    }

    internal static string Report(HomebrewSpell spell, int rank)
    {
        if (spell.BookId == 0) return "";
        static int Dice(int count, int sides) => Enumerable.Range(0,count).Sum(_ => Random.Shared.Next(1,sides+1));
        string result = spell.BookId switch
        {
            163 => $"Огонь · {Dice(20,6)}, дробящий · {Dice(20,6)}",
            181 => $"Огонь · {Dice(4,6)}, излучение · {Dice(4,6)}" + (rank > 5 ? $", добавьте к одному типу · {Dice(rank-5,6)}" : ""),
            296 => $"Звук · {Dice(5,6)}, излучение или некротическая энергия · {Dice(5,6)}",
            214 => $"Дополнительные ходы · {1+Dice(1,4)}",
            291 => $"Цвет луча · {Dice(1,8)}",
            2454 => $"Искажение · {Dice(1,10)}",
            98 => $"Запас хитов сна · {Dice(5 + 2 * (rank - 1),8)}",
            306 => $"Запас хитов ослепления · {Dice(6 + 2 * (rank - 1),10)}",
            49 => $"Дробящий урон · {Dice(rank - 2,8)}, холод · {Dice(4,6)}",
            464 => $"Дополнительно · {Dice(rank,6)}",
            388 => $"Колющий урон при попадании · {Dice(1,10)}",
            218 => "Создано отражений · 3",
            325 => $"Поведение · {Dice(1,10)}",
            3816 => $"Эффект · {Dice(1,4)}",
            _ => spell.Description
        };
        return " · " + result;
    }

    internal static string[] Options(HomebrewSpell spell) => spell.BookId switch
    {
        3052 => ["Нижние планы","Верхние планы"],
        155 => ["Ослепление", "Глухота", "Паралич", "Отравление", "Болезнь · вручную"],
        106 or 401 => ["Кислота","Холод","Огонь","Электричество","Звук"],
        206 => ["Огонь","Холод"],
        3938 => MonsterRules.SkillAbilities.Keys.ToArray(),
        457 => ["Полные хиты","Цель ранена"],
        _ => []
    };

    internal static SpellResult Choose(this SpellResult result, HomebrewSpell spell, string? choice)
    {
        if (choice == null || !Options(spell).Contains(choice)) return result;
        if (spell.BookId == 3052)
            return result with { Effects = [..result.Effects, new SelfEffect
            {
                Parameter = SelfParameter.Immunity,
                DamageTypes = choice == "Нижние планы" ? [DamageType.Fire,DamageType.Poison] : [DamageType.Radiant,DamageType.Necrotic]
            }] };
        if (spell.BookId == 457 && choice == "Цель ранена" && result.Roll is {} toll)
            return result with { Roll = toll with { Amount = toll.Amount with { DieSides = 12 } } };
        if (spell.BookId == 3938)
            return result with { Effects = [..result.Effects,
                new SelfEffect { Parameter = SelfParameter.SkillProficiency, Choice = choice }] };
        if (DamageTypes.Parse(choice) is not {} type) return result;
        var roll = result.Roll;
        if (spell.BookId == 401 && roll != null) roll = roll with { DamageType = type };
        if (spell.BookId == 206)
            roll = new SpellRoll(SpellRollKind.Damage,new(0,null,2,8),type == DamageType.Fire ? DamageType.Cold : DamageType.Fire);
        return result with { Roll = roll, Effects = [..result.Effects,
            new SelfEffect { Parameter = SelfParameter.Resistance, DamageTypes = [type] }] };
    }

    internal static int GroupLimit(HomebrewSpell spell) => spell.BookId switch
    {
        236 => spell.Measures.GetValueOrDefault("Целей до",3),
        170 or 171 => spell.Measures.GetValueOrDefault("Целей до",6),
        _ => 0
    };

    internal static bool SupportsAlly(HomebrewSpell spell) => spell.BookId is
        24 or 33 or 125 or 208 or 264 or 320 or 328 or 2442 or 3815 or 60 or 61 or 88 or 94 or 104 or 106 or 108 or 155 or 185 or 235 or 236 or 286 or 308 or 316 or 368 or 4760;

    internal static void CheckTarget(CharacterSheet sheet, HomebrewSpell spell)
    {
        if (spell.BookId is 33 or 125 or 208 && !Life2014.Dead(sheet))
            throw new ArgumentException("Выберите погибшего союзника и проверьте условия воскрешения.");
        if (spell.BookId == 24 && !Life2014.Dead(sheet))
            throw new ArgumentException("Выберите погибшего союзника. Убедитесь, что с момента смерти прошло не более минуты.");
        if (spell.BookId == 94 && !Life2014.Dying(sheet))
            throw new ArgumentException("Выберите умирающего союзника с 0 хитов.");
        if (spell.BookId == 60 && sheet.Gear.Any(g => g.Worn && Loadout2014.Armor(g)))
            throw new ArgumentException("Для «Доспехов мага» сначала снимите доспех.");
    }

    internal static List<SelfEffect> Apply(CharacterSheet sheet, HomebrewSpell spell, SpellResult result, bool noConcentration = false)
    {
        CheckTarget(sheet, spell);
        if (spell.BookId is 24 or 33 or 125 or 208) Life2014.Rise(sheet);
        if (spell.BookId is 33 or 125 or 320)
            sheet.Current = new HeroStats(sheet).Maximum;
        if (spell.BookId == 320)
            foreach (var state in new[] { "Очарование", "Испуг", "Паралич", "Ошеломление" })
                CombatConditions.Change(sheet.Conditions,sheet.ConditionEnds,state,true,null);
        if (spell.BookId == 94) { sheet.Successes = 3; sheet.Failures = 0; }
        var stats = new HeroStats(sheet);
        int current = sheet.Current ?? stats.Maximum;
        bool timed = spell.BookId > 0 && !spell.Duration.StartsWith("Мгнов") && spell.BookId != 287;
        var effects = stats.Activate(spell.Id, spell.Name, spell.Concentration && !noConcentration, result.Effects,
            bookId: timed ? spell.BookId : 0);
        if (spell.BookId == 108) CombatConditions.Change(sheet.Conditions,sheet.ConditionEnds,"Отравление",true,null);
        if (spell.BookId == 236)
        {
            int difference = new HeroStats(sheet).Maximum - stats.Maximum;
            sheet.Current = Math.Max(0, current + difference);
        }
        return effects;
    }
}
