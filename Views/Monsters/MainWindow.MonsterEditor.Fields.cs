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
    private TextBox AddTextField(Grid grid, string label, string watermark, string key, bool required,
        int column, int row, string? value = null, bool multiline = false, int columnSpan = 1)
    {
        var input = Input(watermark, multiline, value);
        var field = Field(label, input, required);
        Grid.SetColumn(field, column);
        Grid.SetRow(field, row);
        if (columnSpan > 1)
            Grid.SetColumnSpan(field, columnSpan);
        grid.Children.Add(field);
        if (key != "Description" || !_monsterFields.ContainsKey(key))
            _monsterFields[key] = input;
        return input;
    }

    private ComboBox AddComboField(Grid grid, string label, IEnumerable<string> values, string placeholder,
        string key, bool required, int column, int row, string? selected)
    {
        var combo = Select(values, placeholder);
        if (!string.IsNullOrWhiteSpace(selected))
            combo.SelectedItem = selected;
        var field = Field(label, combo, required);
        Grid.SetColumn(field, column);
        Grid.SetRow(field, row);
        grid.Children.Add(field);
        _monsterFields[key] = combo;
        return combo;
    }

    // Один блок вместо трёх списков: для каждого типа урона выбирается отношение к нему.
    private void AddDamageModifierBlock(Grid grid, string[] damageTypes, int column, int row, int rowSpan, Monster? monster)
    {
        var vulnerable = SplitChoices(monster?.Vulnerabilities);
        var resistant = SplitChoices(monster?.Resistances);
        var immune = SplitChoices(monster?.DamageImmunities);
        string[] modes = ["-", "Иммунитет", "Сопротивление", "Уязвимость"];
        var combos = new Dictionary<string, ComboBox>();
        var panel = new StackPanel { Spacing = 6 };

        foreach (var type in damageTypes)
        {
            var combo = new ComboBox
            {
                ItemsSource = modes,
                MinHeight = 34,
                MinWidth = 170,
                Padding = new Thickness(10, 4),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            combo.SelectedIndex = immune.Contains(type) ? 1 : resistant.Contains(type) ? 2 : vulnerable.Contains(type) ? 3 : 0;
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var name = new TextBlock { Text = type, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(combo, 1);
            line.Children.Add(name);
            line.Children.Add(combo);
            panel.Children.Add(line);
            combos[type] = combo;
        }

        var field = Field("Урон: иммунитеты, сопротивления и уязвимости", panel);
        Grid.SetColumn(field, column);
        Grid.SetRow(field, row);
        Grid.SetRowSpan(field, rowSpan);
        grid.Children.Add(field);
        _monsterFields["DamageModifiers"] = new TextBox { Tag = combos, IsVisible = false };
    }

    private List<string> GetDamageTypes(string mode)
    {
        if (!_monsterFields.TryGetValue("DamageModifiers", out var control) ||
            control is not TextBox { Tag: Dictionary<string, ComboBox> combos })
            return [];
        return combos.Where(entry => entry.Value.SelectedItem?.ToString() == mode).Select(entry => entry.Key).ToList();
    }

    private void AddMultiSelect(Grid grid, string label, IEnumerable<string> values, string key,
        int column, int row, List<string>? selected, int columns = 1, int columnSpan = 1, int rowSpan = 1)
    {
        var options = values.ToArray();

        var checkboxes = new List<CheckBox>();

        var panel = new StackPanel
        {
            Spacing = 4
        };

        // Несколько столбцов: пункты идут по столбцам сверху вниз, число пунктов в столбцах отличается не больше чем на один.
        var columnCount = Math.Clamp(columns, 1, Math.Max(1, options.Length));
        var multiColumn = columnCount > 1;
        var columnGrid = new Grid { ColumnSpacing = 12 };
        var rowsPerColumn = (int)Math.Ceiling(options.Length / (double)columnCount);
        if (multiColumn)
        {
            for (var c = 0; c < columnCount; c++)
                columnGrid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            for (var r = 0; r < rowsPerColumn; r++)
                columnGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
        var baseSize = options.Length / columnCount;
        var extraColumns = options.Length % columnCount;
        var optionIndex = 0;

        foreach (var option in options)
        {
            var checkBox = new CheckBox
            {
                Content = option,
                IsChecked = selected?.Contains(option) == true,
                Foreground = Brush.Parse(_isLightTheme ? "#3D4149" : "#C7CAD1"),
                Padding = new Thickness(2)
            };

            if (key == "Skills")
                checkBox.IsCheckedChanged += (_, _) => UpdateDerivedHints();

            checkboxes.Add(checkBox);
            if (multiColumn)
            {
                // Определяем столбец и строку: первые extraColumns столбцов длиннее на один пункт.
                var targetColumn = 0;
                var offset = optionIndex;
                while (true)
                {
                    var size = baseSize + (targetColumn < extraColumns ? 1 : 0);
                    if (offset < size) break;
                    offset -= size;
                    targetColumn++;
                }
                Grid.SetColumn(checkBox, targetColumn);
                Grid.SetRow(checkBox, offset);
                columnGrid.Children.Add(checkBox);
            }
            else
                panel.Children.Add(checkBox);
            optionIndex++;
        }

        if (multiColumn)
            panel.Children.Add(columnGrid);

        // Показываем весь список сразу: высота определяется количеством пунктов.
        var field = Field(label, panel);

        Grid.SetColumn(field, column);
        Grid.SetRow(field, row);
        if (columnSpan > 1)
            Grid.SetColumnSpan(field, columnSpan);
        if (rowSpan > 1)
            Grid.SetRowSpan(field, rowSpan);

        grid.Children.Add(field);

        _monsterFields[key] = new TextBox
        {
            Tag = checkboxes,
            IsVisible = false
        };
    }

    private void AddTextField(StackPanel panel, string label, string watermark, string key,
        bool required, int column, int row, string? value = null, bool multiline = false)
    {
        var input = Input(watermark, multiline, value);
        panel.Children.Add(Field(label, input, required));
        _monsterFields[key] = input;
    }

    private void UpdateChallengeHints(ComboBox challenge)
    {
        var rating = challenge.SelectedItem?.ToString() ?? "0";
        var recommendation = MonsterRules.RecommendationFor(rating);
        SetWatermark("ArmorClass", $"Рекомендуется {recommendation.ArmorClass}");
        SetWatermark("AverageHitPoints", $"Рекомендуется от {recommendation.MinimumHitPoints} до {recommendation.MaximumHitPoints}");
        if (_challengeHints is not null)
            _challengeHints.Text = $"Бонус мастерства {FormatModifier(recommendation.ProficiencyBonus)} · " +
                $"Бонус атаки {FormatModifier(recommendation.AttackBonus)} · " +
                $"Урон за раунд {recommendation.MinimumDamagePerRound}–{recommendation.MaximumDamagePerRound} · " +
                $"СЛ спасброска {recommendation.SaveDc} · " +
                $"Опыт {FormatXp(recommendation.Experience)}";
    }

    private void SetWatermark(string key, string text)
    {
        if (_monsterFields.TryGetValue(key, out var control) && control is TextBox input)
            input.Watermark = text;
    }

    private void UpdateDerivedHints()
    {
        if (_monsterFields.TryGetValue("Ability:Мудрость", out var wisdomControl) &&
            wisdomControl is TextBox wisdomInput)
        {
            var wisdom = ParseInt(wisdomInput.Text) ?? 10;
            var rating = GetSelection("ChallengeRating") ?? "0";
            var proficient = GetSelectedOptions("Skills").Contains("Восприятие");
            var passive = MonsterRules.RecommendedPassivePerception(
                wisdom, proficient, MonsterRules.RecommendationFor(rating).ProficiencyBonus);
            SetWatermark("PassivePerception", $"Рекомендуется {passive}");
        }
        var hitDice = _monsterFields.TryGetValue("ChallengeRating", out var challengeControl) &&
                      challengeControl is ComboBox challenge
            ? MonsterRules.RecommendationFor(challenge.SelectedItem?.ToString() ?? "0")
            : MonsterRules.RecommendationFor("0");
        var enteredAverage = _monsterFields.TryGetValue("AverageHitPoints", out var averageControl) &&
                            averageControl is TextBox averageInput
            ? ParseInt(averageInput.Text) : null;
        var recommendedHitPoints = enteredAverage ??
            ((hitDice.MinimumHitPoints + hitDice.MaximumHitPoints) / 2);
        var hpModifier = _monsterFields.TryGetValue("HitPointModifier", out var modifierControl) &&
                         modifierControl is TextBox modifierInput
            ? ParseInt(modifierInput.Text) ?? 0 : 0;
        var constitution = _monsterFields.TryGetValue("Ability:Телосложение", out var constitutionControl) &&
                           constitutionControl is TextBox constitutionInput
            ? MonsterRules.AbilityModifier(ParseInt(constitutionInput.Text) ?? 10)
            : 0;
        var dieAverage = _monsterFields.TryGetValue("HitDie", out var hitDieControl) &&
                         hitDieControl is ComboBox dieSelector &&
                         dieSelector.SelectedItem?.ToString() is string die &&
                         int.TryParse(die.TrimStart('d'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sides)
            ? (sides + 1) / 2d
            : 4.5;
        // Число костей рассчитывается от введённого среднего значения, если оно задано.
        // Учитываем модификатор хитов и модификатор Телосложения в среднем значении кости.
        var perDieAverage = Math.Max(0.1d, dieAverage + constitution);
        var recommendedDice = Math.Max(1, (int)Math.Ceiling(Math.Max(1, recommendedHitPoints - hpModifier) / perDieAverage));
        SetWatermark("HitDiceCount", $"Рекомендуется {recommendedDice}");
        if (_monsterFields.TryGetValue("Ability:Ловкость", out var dexterityControl) &&
            dexterityControl is TextBox dexterityInput)
            SetWatermark("InitiativeBonus", $"Рекомендуется {FormatModifier(MonsterRules.AbilityModifier(ParseInt(dexterityInput.Text) ?? 10))}");
    }

    private static void UpdateAbilityModifier(int index, TextBox input)
    {
        var parent = input.Parent as StackPanel;
        if (parent?.Children.OfType<TextBlock>().LastOrDefault() is { } hint)
            UpdateAbilityHint(hint, input);
    }

    private static void UpdateAbilityHint(TextBlock hint, TextBox input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            hint.Text = "Рекомендуется 10 · модификатор +0";
            return;
        }
        var score = ParseInt(input.Text);
        hint.Text = score is >= 1 and <= 30
            ? $"Модификатор {FormatModifier(MonsterRules.AbilityModifier(score.Value))}"
            : "Введите значение от 1 до 30";
    }
}
