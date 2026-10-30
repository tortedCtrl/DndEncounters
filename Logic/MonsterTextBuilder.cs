namespace DndEncounters;

/// <summary>Текстовое описание статблока монстра.</summary>
public static class MonsterTextBuilder
{
    public static string MonsterDetails(Monster monster)
    {
        var values = new List<string>();

        void Add(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                values.Add(value);
        }

        void AddDetail(string title, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                Add($"{title} {value}");
        }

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

        void AddSection(string title, string? content)
        {
            if (!string.IsNullOrWhiteSpace(content))
            {
                if (values.Count > 0)
                    values.Add("");

                values.Add($"— {title.ToUpperInvariant()} —");
                values.Add(content);
            }
        }

        // Основная информация
        AddGroup(
            $"*{monster.Size} {monster.Type}{(string.IsNullOrWhiteSpace(monster.Alignment) ? "" : $", {monster.Alignment}")}*",
            $"Класс доспеха {monster.ArmorClass}{(string.IsNullOrWhiteSpace(monster.ArmorType) ? "" : $" ({monster.ArmorType})")}",
            $"Хиты {monster.EffectiveHitPoints} ({monster.HitDiceCount}{monster.HitDie}{FormatModifier(monster.HitPointModifier ?? 0)})",
            $"Скорость {monster.Speed}"
        );

        // Характеристики
        AddGroup(
            $"Характеристики: {string.Join(", ", monster.Abilities.Select(entry => $"{entry.Key} {entry.Value} ({FormatModifier(MonsterRules.AbilityModifier(entry.Value))})"))}"
        );

    // Спасброски
    var savingThrows = monster.SavingThrows
        .Select(name =>
            $"{name} {FormatModifier(MonsterRules.GetSaveModifier(
                name,
                monster.Abilities,
                monster.ProficiencyBonus))}");

    var savingThrowsText = string.Join(", ", savingThrows);

    // Навыки
    var skills = monster.Skills
        .Select(name =>
            $"{name} {FormatModifier(MonsterRules.GetSkillModifier(
                name,
                monster.Abilities,
                monster.ProficiencyBonus))}");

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
            $"Инициатива {FormatModifier(monster.InitiativeBonus ?? 0)}"
        );

        // Среда обитания
        AddGroup(
            string.IsNullOrWhiteSpace(monster.Habitat) ? "" : $"Среда обитания {monster.Habitat}"
        );

        // Боевые разделы и описание
        AddSection("Особенности", monster.Traits);
        AddSection("Действия", monster.Actions);
        AddSection("Бонусные действия", monster.BonusActions);
        AddSection("Реакции", monster.Reactions);
        AddSection("Легендарные действия", monster.LegendaryActions);
        AddSection("Логово", monster.Lair);
        AddSection("Описание", monster.Description);

        return string.Join(Environment.NewLine, values);
    }

    public static void AddDetail(List<string> values, string label, string? content)
    {
        if (!string.IsNullOrWhiteSpace(content))
            values.Add($"{label}: {content}");
    }
}
