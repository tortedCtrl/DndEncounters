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

public partial class MainWindow : Window
{
    private void SaveMonster(Monster? original)
    {
        var name = GetText("Name");
        var size = GetSelection("Size");
        var type = GetSelection("Type");
        var rating = GetSelection("ChallengeRating");
        var ac = ParseInt(GetText("ArmorClass"));
        var averageHp = ParseInt(GetText("AverageHitPoints"));
        var hitDice = ParseInt(GetText("HitDiceCount"));
        var hitDie = GetSelection("HitDie");
        if (string.IsNullOrWhiteSpace(name) || size is null || type is null || rating is null || hitDie is null)
        {
            ShowStatus("Заполните имя, размер, тип и опасность существа.", isError: true);
            return;
        }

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

        var recommendation = MonsterRules.RecommendationFor(rating);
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
        var resolvedHitPoints = ParseInt(GetText("AverageHitPoints")) ??
            (recommendation.MinimumHitPoints + recommendation.MaximumHitPoints) / 2;
        var constitutionModifier = MonsterRules.AbilityModifier(abilities.GetValueOrDefault("Телосложение", 10));
        var resolvedHitDiceCount = ParseInt(GetText("HitDiceCount")) ??
            Math.Max(1, (int)Math.Ceiling(resolvedHitPoints / Math.Max(1d, (int.Parse(hitDie[1..], CultureInfo.InvariantCulture) + 1) / 2d + constitutionModifier)));
        var monster = new Monster
        {
            Id = original?.Id ?? Guid.NewGuid(),
            Name = name.Trim(),
            Size = size,
            Type = type,
            Alignment = GetSelection("Alignment") ?? "",
            Description = GetText("Description"),
            ChallengeRating = rating,
            ArmorClass = ac ?? recommendation.ArmorClass,
            ArmorType = GetText("ArmorType"),
            AverageHitPoints = averageHp ?? resolvedHitPoints,
            HitDiceCount = hitDice ?? resolvedHitDiceCount,
            HitDie = hitDie,
            HitPointModifier = ParseInt(GetText("HitPointModifier")),
            Abilities = abilities,
            Speed = GetText("Speed"),
            SavingThrows = savingThrows,
            Skills = skills,
            InitiativeBonus = ParseInt(GetText("InitiativeBonus")) ?? MonsterRules.AbilityModifier(dexterityScore),
            PassivePerception = ParseInt(GetText("PassivePerception")) ??
                MonsterRules.RecommendedPassivePerception(wisdomScore, skills.Contains("Восприятие"), recommendation.ProficiencyBonus),
            Vulnerabilities = string.Join(", ", GetDamageTypes("Уязвимость")),
            Resistances = string.Join(", ", GetDamageTypes("Сопротивление")),
            DamageImmunities = string.Join(", ", GetDamageTypes("Иммунитет")),
            ConditionImmunities = string.Join(", ", GetSelectedOptions("ConditionImmunities")),
            Senses = GetText("Senses"),
            Languages = string.Join(", ", GetSelectedOptions("Languages")),
            Habitat = GetText("Habitat"),
            Traits = GetText("Traits"),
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
        try
        {
            var existingIndex = _monsters.FindIndex(item => item.Id == monster.Id);
            if (existingIndex >= 0)
                _monsters[existingIndex] = monster;
            else
                _monsters.Add(monster);
            _store.Save("monsters.json", _monsters);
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
