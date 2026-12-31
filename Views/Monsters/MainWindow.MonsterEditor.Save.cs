using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Avalonia.Styling;

namespace DndEncounters;

public partial class MainWindow
{
    private void SaveMonster(Monster? original, MonsterSpellcasting? spellcasting, bool asDraft = false)
    {
        var name = GetText("Name");
        var size = GetSelection("Size");
        var type = GetSelection("Type");
        var rating = GetSelection("ChallengeRating");
        var ac = ParseInt(GetText("ArmorClass"));
        var averageHp = ParseInt(GetText("AverageHitPoints"));
        var hitDice = ParseInt(GetText("HitDiceCount"));
        var hitDie = GetSelection("HitDie");
        if (!asDraft && (string.IsNullOrWhiteSpace(name) || size is null || type is null || rating is null || hitDie is null))
        {
            ShowStatus("Заполните имя, размер, тип и опасность существа.", isError: true);
            return;
        }

        size ??= "";
        type ??= "";
        rating ??= "0";
        hitDie ??= "";
        var abilities = new Dictionary<string, int>();
        foreach (var ability in MonsterRules.AbilityNames)
        {
            var rawScore = GetText($"Ability:{ability}");
            var score = string.IsNullOrWhiteSpace(rawScore) ? 10 : ParseInt(rawScore);
            if (score is not (>= 1 and <= 30))
            {
                ShowStatus($"Для характеристики «{ability}» введите целое число от 1 до 30.", isError: true);
                return;
            }
            abilities[ability] = score.Value;
        }

        if (spellcasting?.ValidationError() is { } error)
        {
            ShowStatus(error, isError: true);
            return;
        }

        var recommendation = MonsterRules.RecommendationFor(rating);
        string PreserveList(string key, string? originalText)
        {
            var selected = GetSelectedOptions(key);
            return originalText != null && selected.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(SplitChoices(originalText))
                ? originalText : string.Join(", ",selected);
        }
        var savingThrows = GetSelectedOptions("SavingThrows");
        var skills = GetSelectedOptions("Skills");
        var wisdomScore = abilities.GetValueOrDefault("Мудрость", 10);
        var dexterityScore = abilities.GetValueOrDefault("Ловкость", 10);
        if (GetText("ArmorClass") is { Length: > 0 } armorText && ParseInt(armorText) is null)
        {
            ShowStatus("Класс доспеха должен быть целым числом.", isError: true);
            return;
        }
        if (GetText("AverageHitPoints") is { Length: > 0 } hpText && ParseInt(hpText) is null)
        {
            ShowStatus("Среднее количество хитов должно быть целым числом.", isError: true);
            return;
        }
        if (GetText("HitDiceCount") is { Length: > 0 } diceText && ParseInt(diceText) is null)
        {
            ShowStatus("Количество костей должно быть целым числом.", isError: true);
            return;
        }
        if (ParseInt(GetText("ArmorClass")) is < 0 or > 30 ||
            ParseInt(GetText("AverageHitPoints")) is <= 0 ||
            ParseInt(GetText("HitDiceCount")) is <= 0)
        {
            ShowStatus("КД не может быть отрицательным, хиты и количество костей должны быть больше нуля.", isError: true);
            return;
        }
        var resolvedHitPoints = averageHp ?? recommendation.AverageHitPoints;
        var monster = new Monster
        {
            Id = original?.Id ?? Guid.NewGuid(),
            AdditionalData = original?.AdditionalData is { } data ? new(data) : null,
            Name = name.Trim(),
            Edition = original?.Edition, Source = original?.Source ?? "", SourceUrl = original?.SourceUrl ?? "",
            EnglishName = original?.EnglishName ?? "",
            HitPointText = original != null && original.AverageHitPoints == averageHp &&
                original.HitDiceCount == hitDice && original.HitDie == hitDie &&
                original.HitPointModifier == ParseInt(GetText("HitPointModifier")) ? original.HitPointText : "",
            PrintedBonuses = original?.PrintedBonuses.Where(pair => rating == original.ChallengeRating &&
                (skills.Contains(pair.Key) || savingThrows.Contains(pair.Key)) &&
                abilities.GetValueOrDefault(MonsterRules.SkillAbilities.GetValueOrDefault(pair.Key,pair.Key)) ==
                original.Abilities.GetValueOrDefault(MonsterRules.SkillAbilities.GetValueOrDefault(pair.Key,pair.Key)))
                .ToDictionary() ?? [],
            Size = size,
            Type = type,
            Alignment = GetSelection("Alignment") ?? "",
            Description = GetText("Description"),
            ChallengeRating = rating,
            ArmorClass = ac ?? recommendation.ArmorClass,
            ArmorType = GetText("ArmorType"),
            AverageHitPoints = resolvedHitPoints,
            HitDiceCount = hitDice ?? MonsterRules.DefaultHitDice(resolvedHitPoints, hitDie, abilities.GetValueOrDefault("Телосложение", 10)),
            HitDie = hitDie,
            HitPointModifier = ParseInt(GetText("HitPointModifier")),
            Abilities = abilities,
            Speed = GetText("Speed"),
            SavingThrows = savingThrows,
            Skills = skills,
            InitiativeBonus = MonsterRules.InitiativeBonus(dexterityScore, ParseInt(GetText("InitiativeBonus"))),
            PassivePerception = ParseInt(GetText("PassivePerception")) ??
                MonsterRules.RecommendedPassivePerception(wisdomScore, skills.Contains("Восприятие"), recommendation.ProficiencyBonus),
            Vulnerabilities = original?.Vulnerabilities ?? "",
            Resistances = original?.Resistances ?? "",
            DamageImmunities = original?.DamageImmunities ?? "",
            ConditionImmunities = PreserveList("ConditionImmunities",original?.ConditionImmunities),
            Senses = GetText("Senses"),
            Languages = PreserveList("Languages",original?.Languages),
            Habitat = GetText("Habitat"),
            Traits = GetText("Traits"),
            Spellcasting = spellcasting,
            Actions = GetText("Actions"),
            BonusActions = GetText("BonusActions"),
            Reactions = GetText("Reactions"),
            LegendaryActions = GetText("LegendaryActions"),
            Lair = GetText("Lair"),
            ImagePaths = _pendingImages.ToList(),
            SelectedImageIndex = _pendingImages.Count == 0
                ? null
                : Math.Clamp(_pendingSelectedImage, 0, _pendingImages.Count - 1)
        };
        foreach (var (damageType, combo) in _damageModifiers)
            if (combo.SelectedIndex >= 0)
                monster.SetDamageModifier(damageType, DamageModes[combo.SelectedIndex].Value);

        if (asDraft) { KeepDraft(monster); return; }
        try
        {
            var updated = _monsters.ToList();
            var existingIndex = updated.FindIndex(item => item.Id == monster.Id);
            if (existingIndex >= 0)
                updated[existingIndex] = monster;
            else
                updated.Add(monster);
            _store.Save("monsters.json", updated, monster.Id);
            _monsters.Clear();
            _monsters.AddRange(updated);
            ShowMonsterCollection();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowStatus($"Не удалось сохранить монстра: {exception.Message}", isError: true);
        }
    }

    private string GetText(string key) =>
        _monsterFields.TryGetValue(key, out var control) && control is TextBox input ? input.Text?.Trim() ?? "" : "";

    private string? GetSelection(string key) =>
        _monsterFields.TryGetValue(key, out var control) && control is ComboBox combo ? combo.SelectedItem?.ToString() : null;

    private Control? GetControl(string key) => _monsterFields.GetValueOrDefault(key);

    private List<string> GetSelectedOptions(string key)
    {
        if (!_monsterFields.TryGetValue(key, out var control) || control is not TextBox { Tag: List<CheckBox> options })
            return [];
        return options.Where(box => box.IsChecked == true).Select(box => box.Content?.ToString() ?? "").ToList();
    }
}
