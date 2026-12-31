using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Func<(SpellRoll? Roll, string? Error)> AddSpellRollEditor(StackPanel parent, SpellRoll? saved)
    {
        var none = new RadioButton { Content = "Без броска", IsChecked = saved == null };
        var damage = new RadioButton { Content = "Урон", IsChecked = saved?.Kind == SpellRollKind.Damage };
        var healing = new RadioButton { Content = "Лечение", IsChecked = saved?.Kind == SpellRollKind.Healing };
        parent.Children.Add(new WrapPanel { ItemSpacing = 18, Children = { none, damage, healing } });

        var count = Input("Количество костей", text: saved?.Amount.DiceCount.ToString() ?? "1");
        var die = Select(SpellRoll.Sides.Select(n => $"к{n}"), "Вид кости");
        die.SelectedIndex = Array.IndexOf(SpellRoll.Sides, saved?.Amount.DieSides ?? 6);
        var bonus = Input("0", text: saved?.Amount.Constant.ToString());
        var types = DamageTypes.All;
        var type = Select(["Без типа", .. types.Select(t => t.Name)], "Тип урона");
        type.SelectedIndex = saved?.DamageType is { } value ? types.Select(t => t.Type).ToList().IndexOf(value) + 1 : 0;
        var typeField = Field("Тип урона", type);
        var inputs = FieldRow("*,*,*,*", Field("Количество костей (0 для фиксированного лечения)", count, true), Field("Вид кости", die, true),
            Field("Модификатор", bonus), typeField);
        var preview = new Border();
        var editor = new StackPanel { Spacing = 8, Children = { inputs, preview } };
        parent.Children.Add(editor);

        (SpellRoll? Roll, string? Error) Read()
        {
            if (none.IsChecked == true) return (null, null);
            var modifier = string.IsNullOrWhiteSpace(bonus.Text) ? 0 : ParseInt(bonus.Text);
            if (modifier == null) return (null, "Модификатор броска должен быть целым числом.");
            var isDamage = damage.IsChecked == true;
            var amount = new EffectAmount(modifier.Value, DiceCount: ParseInt(count.Text) ?? -1,
                DieSides: ParseInt(count.Text) != 0 && die.SelectedIndex >= 0 ? SpellRoll.Sides[die.SelectedIndex] : 0);
            var roll = new SpellRoll(isDamage ? SpellRollKind.Damage : SpellRollKind.Healing, amount,
                isDamage && type.SelectedIndex > 0 ? types[type.SelectedIndex - 1].Type : null);
            return (roll, roll.ValidationError());
        }

        void Refresh()
        {
            editor.IsVisible = none.IsChecked != true;
            typeField.IsVisible = damage.IsChecked == true;
            if (!editor.IsVisible) return;
            var (roll, error) = Read();
            preview.Child = error == null ? SpellRollButton(roll!)
                : new TextBlock { Text = error, TextWrapping = TextWrapping.Wrap };
        }
        foreach (var button in new[] { none, damage, healing })
            button.IsCheckedChanged += (_, _) => Refresh();
        count.TextChanging += (_, _) => Refresh();
        bonus.TextChanging += (_, _) => Refresh();
        die.SelectionChanged += (_, _) => Refresh();
        type.SelectionChanged += (_, _) => Refresh();
        Refresh();
        return Read;
    }

    private Button SpellRollButton(SpellRoll roll)
    {
        var label = roll.Label();
        var button = new Button
        {
            Content = new TextBlock { Text = label, TextDecorations = TextDecorations.Underline },
            HorizontalAlignment = HorizontalAlignment.Left, Cursor = new Cursor(StandardCursorType.Hand),
            Classes = { "quiet" }
        };
        ToolTip.SetTip(button, "Бросить кости");
        button.Click += (_, _) => ShowRoll(roll, label, TopLevel.GetTopLevel(button) as Window);
        return button;
    }

    private void ShowRoll(SpellRoll roll, string label, Window? owner, DescriptionRoll? description = null)
    {
        var total = new TextBlock { FontSize = 38, FontWeight = FontWeight.Bold };
        var breakdown = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
        void Throw()
        {
            var (dice, sum) = roll.Roll();
            total.Text = description?.Threshold != null
                ? $"{sum} · {(description.Recharged(sum) ? "Готово" : "Не готово")}"
                : sum.ToString();
            var modifier = roll.Amount.Constant;
            breakdown.Text = description != null && dice.Length > 20 ? $"{label} = {sum}" :
                dice.Length == 0 ? "Фиксированное лечение" : string.Join(" + ", dice) +
                (modifier == 0 ? "" : $" {(modifier > 0 ? "+" : "−")} {Math.Abs((long)modifier)}") + $" = {sum}";
        }
        Throw();
        if (description != null)
        {
            total.FontSize = 23;
            ShowToast(new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                    total, breakdown
                }
            });
            return;
        }
        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = label, FontSize = 18, FontWeight = FontWeight.SemiBold },
                total, ActionButton("Бросить ещё раз", Throw), breakdown
            }
        };
        ShowSpellWindow("Бросок костей", body, owner);
    }
}
