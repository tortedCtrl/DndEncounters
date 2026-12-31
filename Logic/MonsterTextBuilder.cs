namespace DndEncounters;

/// <summary>Текстовое описание статблока монстра.</summary>
public static class MonsterTextBuilder
{
    internal sealed record SpellRow(string Label, MonsterSpell[] Spells, string Ending);

    internal sealed record SpellDescription(string Introduction, List<SpellRow> Rows)
    {
        public const string Title = "Использование заклинаний.";

        // Текстовая разметка для PDF и текстового статблока. В окне у ссылок остаются идентификаторы.
        public string FormattedText()
        {
            var lines = new List<string> { $"***{Title}*** {Introduction}" };
            foreach (var row in Rows)
            {
                var names = string.Join(", ", row.Spells.Select(s => $"__*{s.Name}*__"));
                lines.Add($"- **{row.Label}**" + (names.Length > 0 ? " " + names : "") + row.Ending);
            }
            return string.Join(Environment.NewLine, lines);
        }
    }

    internal static SpellDescription? DescribeSpells(Monster monster) =>
        monster.Spellcasting is { } caster
            ? DescribeSpells(caster, monster.Name, monster.Abilities.GetValueOrDefault(caster.Ability, 10),
                monster.ProficiencyBonus)
            : null;

    internal static string MonsterTraits(Monster monster)
    {
        if (DescribeSpells(monster) is not { } casting) return monster.Traits;
        var text = casting.FormattedText();
        return string.IsNullOrWhiteSpace(monster.Traits) ? text : monster.Traits + Environment.NewLine + text;
    }

    internal static SpellDescription DescribeSpells(MonsterSpellcasting caster, string name, int score, int proficiency)
    {
        var (dc, attack) = GameRules.SpellcastingBonuses(score, proficiency);
        var subject = string.IsNullOrWhiteSpace(name) ? "Существо" : name;
        var introduction = $"{subject} — заклинатель {caster.Level}-го уровня. " +
            $"Базовая характеристика — {caster.Ability} (СЛ спасброска от заклинаний {dc}, " +
            $"{FormatModifier(attack)} к броскам атаки заклинанием).";
        if (caster.SourceRules)
        {
            introduction = caster.Level == 0 ? "" : $"{subject} — заклинатель {caster.Level}-го уровня. ";
            if (caster.Ability != "") introduction += $"Базовая характеристика — {caster.Ability}. ";
            if (caster.SaveDc is int save) introduction += $"СЛ спасброска {save}. ";
            if (caster.AttackBonus is int bonus) introduction += $"Атака заклинанием {FormatModifier(bonus)}. ";
            introduction = introduction.TrimEnd();
        }
        else if (caster.Spells.Count > 0) introduction += " Подготовлены следующие заклинания:";
        var rows = new List<SpellRow>();
        foreach (var group in caster.Spells.Where(s => s.Usage != "").GroupBy(s => s.Usage))
            rows.Add(new SpellRow(group.Key + ":",group.ToArray(),";"));
        var spells = caster.Spells.Where(s => s.Usage == "").OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToLookup(s => s.Level);
        for (var level = 0; level <= 9; level++)
        {
            var count = caster.Slots.GetValueOrDefault(level);
            if (count == 0 && !spells.Contains(level)) continue;
            var slots = (count % 100) switch
            {
                >= 11 and <= 14 => "ячеек",
                _ when count % 10 == 1 => "ячейка",
                _ when count % 10 is >= 2 and <= 4 => "ячейки",
                _ => "ячеек"
            };
            var label = level == 0 ? "Заговоры (неограниченно)" : $"{level}-й уровень";
            if (count > 0) label += $" ({count} {slots})";
            if (spells.Contains(level)) label += ":";
            rows.Add(new SpellRow(label, spells[level].ToArray(), ";"));
        }
        if (rows.Count > 0) rows[^1] = rows[^1] with { Ending = "." };
        return new SpellDescription(introduction, rows);
    }

    public static string MonsterDetails(Monster monster)
    {
        var (before, after) = MonsterDetailParts(monster);
        if (DescribeSpells(monster) is { } casting)
            before += Environment.NewLine + casting.FormattedText();
        return after.Length == 0 ? before : before + Environment.NewLine + Environment.NewLine + after;
    }

    internal static (string Before, string After) MonsterDetailParts(Monster monster)
    {
        var values = new List<string>();

        void AddGroup(params string[] items)
        {
            var validItems = items
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .ToList();

            if (validItems.Count > 0)
            {
                if (values.Count > 0)
                    values.Add("");

                values.AddRange(validItems);
            }
        }

        void AddSection(string title, string? content, bool showHeading = false)
        {
            if (showHeading || !string.IsNullOrWhiteSpace(content))
            {
                if (values.Count > 0)
                    values.Add("");

                values.Add($"— {title.ToUpperInvariant()} —");
                if (!string.IsNullOrWhiteSpace(content)) values.Add(content);
            }
        }

        // Основная информация
        AddGroup(
            $"*{monster.Size} {monster.Type}{(string.IsNullOrWhiteSpace(monster.Alignment) ? "" : $", {monster.Alignment}")}*",
            $"Класс доспеха {monster.ArmorClass}{(string.IsNullOrWhiteSpace(monster.ArmorType) ? "" : $" ({monster.ArmorType})")}",
            monster.HitPointText != "" ? $"Хиты {monster.HitPointText}" : $"Хиты {monster.EffectiveHitPoints} ({monster.HitDiceCount}{monster.HitDie}{FormatModifier(monster.HitPointModifier ?? 0)})",
            $"Скорость {monster.Speed}"
        );

        // Характеристики
        AddGroup(
            $"Характеристики: {string.Join(", ", monster.Abilities.Select(entry => $"{entry.Key} {entry.Value} ({FormatModifier(MonsterRules.AbilityModifier(entry.Value))})"))}"
        );

    // Спасброски
    var savingThrows = monster.SavingThrows
        .Select(name =>
            $"{name} {FormatModifier(monster.PrintedBonuses.GetValueOrDefault(name,MonsterRules.GetSaveModifier(
                name,
                monster.Abilities,
                monster.ProficiencyBonus)))}");

    var savingThrowsText = string.Join(", ", savingThrows);

    // Навыки
    var skills = monster.Skills
        .Select(name =>
            $"{name} {FormatModifier(monster.PrintedBonuses.GetValueOrDefault(name,MonsterRules.GetSkillModifier(
                name,
                monster.Abilities,
                monster.ProficiencyBonus)))}");

    var skillsText = string.Join(", ", skills);

    AddGroup(
        string.IsNullOrWhiteSpace(savingThrowsText)
            ? ""
            : $"Спасброски {savingThrowsText}",
        string.IsNullOrWhiteSpace(skillsText)
            ? ""
            : $"Навыки {skillsText}"
    );

        // Защита
        AddGroup(
            string.IsNullOrWhiteSpace(monster.Vulnerabilities) ? "" : $"Уязвимость к урону {monster.Vulnerabilities}",
            string.IsNullOrWhiteSpace(monster.Resistances) ? "" : $"Сопротивление урону {monster.Resistances}",
            string.IsNullOrWhiteSpace(monster.DamageImmunities) ? "" : $"Иммунитет к урону {monster.DamageImmunities}",
            string.IsNullOrWhiteSpace(monster.ConditionImmunities) ? "" : $"Иммунитет к состоянию {monster.ConditionImmunities}"
        );

        // Чувства и языки
        AddGroup(
            string.IsNullOrWhiteSpace(monster.Senses) && monster.PassivePerception == null
                ? ""
                : $"Чувства{(string.IsNullOrWhiteSpace(monster.Senses) ? "" : $" {monster.Senses}")} · Пассивное восприятие {monster.PassivePerception ?? 10}",
            string.IsNullOrWhiteSpace(monster.Languages) ? "" : $"Языки {monster.Languages}"
        );

        // Боевые показатели
        AddGroup(
            $"Опасность {monster.ChallengeRating} ({FormatXp(MonsterRules.ExperienceFor(monster.ChallengeRating))} опыта)",
            $"Бонус мастерства {FormatModifier(monster.ProficiencyBonus)}",
            $"Инициатива {FormatModifier(monster.EffectiveInitiativeBonus)}"
        );

        // Среда обитания
        AddGroup(
            string.IsNullOrWhiteSpace(monster.Habitat) ? "" : $"Среда обитания {monster.Habitat}"
        );

        // Боевые разделы и описание
        AddSection("Особенности", monster.Traits, monster.Spellcasting != null);
        var before = string.Join(Environment.NewLine, values);
        values.Clear();
        AddSection("Действия", monster.Actions);
        AddSection("Бонусные действия", monster.BonusActions);
        AddSection("Реакции", monster.Reactions);
        AddSection("Легендарные действия", monster.LegendaryActions);
        AddSection("Логово", monster.Lair);
        AddSection("Описание", monster.Description);

        return (before, string.Join(Environment.NewLine, values));
    }

    public static void AddDetail(List<string> values, string label, string? content)
    {
        if (!string.IsNullOrWhiteSpace(content))
            values.Add($"{label}: {content}");
    }
}
