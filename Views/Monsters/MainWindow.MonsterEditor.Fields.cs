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
        if (!string.IsNullOrWhiteSpace(selected) && !values.Contains(selected)) values = values.Append(selected);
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

    private static readonly (DamageModifier Value, string Label)[] DamageModes =
    [
        (DamageModifier.Normal, "-"),
        (DamageModifier.Immunity, "Иммунитет"),
        (DamageModifier.Resistance, "Сопротивление"),
        (DamageModifier.Vulnerability, "Уязвимость")
    ];

    private void AddDamageModifierBlock(Grid grid, int column, int row, int rowSpan, Monster? monster)
    {
        _damageModifiers.Clear();
        var modes = DamageModes.Select(mode => mode.Label).ToArray();
        var panel = new StackPanel { Spacing = 6 };

        foreach (var (type, label) in DamageTypes.All)
        {
            var combo = new ComboBox
            {
                ItemsSource = modes,
                MinHeight = 34,
                MinWidth = 170,
                Padding = new Thickness(10, 4),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var modifier = monster?.ModifierFor(type) ?? DamageModifier.Normal;
            combo.SelectedIndex = Array.FindIndex(DamageModes, mode => mode.Value == modifier);
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var name = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(combo, 1);
            line.Children.Add(name);
            line.Children.Add(combo);
            panel.Children.Add(line);
            _damageModifiers[type] = combo;
        }

        var field = Field("Урон: иммунитеты, сопротивления и уязвимости", panel);
        Grid.SetColumn(field, column);
        Grid.SetRow(field, row);
        Grid.SetRowSpan(field, rowSpan);
        grid.Children.Add(field);
    }

    private void AddMultiSelect(Grid grid, string label, IEnumerable<string> values, string key,
        int column, int row, List<string>? selected, int columns = 1, int columnSpan = 1, int rowSpan = 1)
    {
        var options = values.Union(selected ?? [],StringComparer.OrdinalIgnoreCase).ToArray();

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
                IsChecked = selected?.Contains(option,StringComparer.OrdinalIgnoreCase) == true,
                Foreground = ThemeBrush("LabelBrush"),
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
        var recommendation = MonsterRules.RecommendationFor(GetSelection("ChallengeRating") ?? "0");
        if (_monsterFields.ContainsKey("Ability:Мудрость"))
        {
            var wisdom = ParseInt(GetText("Ability:Мудрость")) ?? 10;
            var proficient = GetSelectedOptions("Skills").Contains("Восприятие");
            var passive = MonsterRules.RecommendedPassivePerception(wisdom, proficient, recommendation.ProficiencyBonus);
            SetWatermark("PassivePerception", $"Рекомендуется {passive}");
        }
        var recommendedDice = MonsterRules.SuggestedHitDice(
            ParseInt(GetText("AverageHitPoints")) ?? recommendation.AverageHitPoints,
            GetSelection("HitDie") ?? "d8",
            ParseInt(GetText("Ability:Телосложение")) ?? 10,
            ParseInt(GetText("HitPointModifier")) ?? 0);
        SetWatermark("HitDiceCount", $"Рекомендуется {recommendedDice}");
        if (_monsterFields.TryGetValue("Ability:Ловкость", out var dexterityControl) &&
            dexterityControl is TextBox dexterityInput)
            SetWatermark("InitiativeBonus", $"Рекомендуется {FormatModifier(MonsterRules.InitiativeBonus(ParseInt(dexterityInput.Text) ?? 10))}");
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
