using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Func<MonsterSpellcasting?> AddSpellcastingEditor(StackPanel parent, MonsterSpellcasting? original,
        TextBox name, ComboBox challenge, StackPanel spellEditor)
    {
        var enabled = new CheckBox { Content = "Заклинатель", IsChecked = original != null };
        var panel = new StackPanel { Spacing = 12 };
        var removal = new TextBlock
        {
            Text = "При сохранении настройки заклинателя будут удалены. Верните галочку, чтобы их оставить.",
            Foreground = MutedBrushValue, TextWrapping = TextWrapping.Wrap
        };
        parent.Children.Add(enabled);
        parent.Children.Add(removal);
        parent.Children.Add(panel);

        var level = Select(Enumerable.Range(1, 20).Select(n => n.ToString()), "Уровень заклинателя");
        if (original?.SourceRules == true)
            level.ItemsSource = Enumerable.Range(1,20).Select(n => n.ToString()).Append("Без уровня").ToArray();
        level.SelectedIndex = original?.Level == 0 ? 20 : (original?.Level ?? 1) - 1;
        var ability = Select(MonsterRules.AbilityNames, "Характеристика");
        ability.SelectedItem = original?.Ability ?? "Интеллект";
        var preview = new Border();
        panel.Children.Add(preview);
        panel.Children.Add(FieldRow("*,*", Field("Уровень заклинателя", level), Field("Заклинательская характеристика", ability)));

        var slots = new Dictionary<int, TextBox>();
        var row = new WrapPanel { ItemSpacing = 10, LineSpacing = 8 };
        foreach (var rank in SpellLevels.Skip(1))
        {
            var input = Input("0", text: original?.Slots.TryGetValue(rank, out var count) == true ? count.ToString() : "");
            input.Width = 78;
            slots.Add(rank, input);
            row.Children.Add(Field($"{rank}-й ур.", input));
        }
        panel.Children.Add(Field("Количество ячеек по уровням", row));

        var selected = original?.Spells.ToDictionary(s => s.Id) ?? [];
        MonsterSpellcasting? Read()
        {
            if (enabled.IsChecked != true) return null;
            var counts = new Dictionary<int, int>();
            foreach (var (rank, input) in slots)
            {
                if (string.IsNullOrWhiteSpace(input.Text)) continue;
                var count = ParseInt(input.Text) ?? -1;
                if (count != 0) counts[rank] = count;
            }
            int rankValue = level.SelectedIndex == 20 ? 0 : level.SelectedIndex + 1;
            var stat = ability.SelectedItem as string ?? "";
            if (original?.SourceRules == true && original.Ability == stat && original.Level == rankValue)
            {
                var source = original with { Slots = counts, Spells = [.. selected.Values] };
                if (stat == "" || _editingMonster == null ||
                    _editingMonster.ChallengeRating == challenge.SelectedItem as string &&
                    _editingMonster.Abilities.GetValueOrDefault(stat) == ParseInt(GetText($"Ability:{stat}")))
                    return source;
                return source with { SaveDc = null, AttackBonus = null, SourceRules = rankValue == 0 };
            }
            return new(rankValue,stat,counts,[.. selected.Values]) { SourceRules = rankValue == 0 };
        }

        void Refresh()
        {
            if (Read() is not { } caster) return;
            if (caster.ValidationError() is { } error)
            {
                preview.Child = new TextBlock { Text = error, TextWrapping = TextWrapping.Wrap };
                return;
            }
            var raw = caster.Ability == "" ? "" : GetText($"Ability:{caster.Ability}");
            var score = raw.Length == 0 ? 10 : ParseInt(raw);
            var proficiency = MonsterRules.RecommendationFor(challenge.SelectedItem as string ?? "0").ProficiencyBonus;
            preview.Child = score is >= 1 and <= 30
                ? SpellcastingView(DescribeSpells(caster, name.Text?.Trim() ?? "", score.Value, proficiency))
                : new TextBlock
                {
                    Text = $"Для характеристики «{caster.Ability}» введите целое число от 1 до 30.",
                    TextWrapping = TextWrapping.Wrap
                };
        }

        var picker = new StackPanel { Spacing = 8 };
        var sort = new SortState { Index = 1 };
        var library = new StackPanel { Spacing = 10 };
        var browse = Collapsible("Заклинания из библиотеки", library);
        library.Children.Add(ActionButton("Создать заклинание", OpenEditor, primary: true));
        library.Children.Add(picker);
        panel.Children.Add(browse);
        panel.Children.Add(spellEditor);

        void OpenEditor()
        {
            enabled.IsEnabled = false;
            browse.IsVisible = false;
            spellEditor.IsVisible = true;
            AddSpellEditor(spellEditor, null, spell =>
            {
                spellEditor.Children.Clear();
                spellEditor.IsVisible = false;
                enabled.IsEnabled = true;
                browse.IsVisible = true;
                if (spell != null)
                {
                    selected[spell.Id] = new MonsterSpell(spell.Id, spell.Name, spell.Level);
                    picker.Children.Clear();
                    AddSpellPicker(picker, selected, Refresh, sort, canCreate: true);
                    Refresh();
                    ShowToast(new TextBlock
                    {
                        Text = $"«{spell.Name}» сохранено в библиотеке и выбрано для монстра.",
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                Dispatcher.UIThread.Post(() => preview.BringIntoView(), DispatcherPriority.Background);
            });
        }

        void Toggle()
        {
            panel.IsVisible = enabled.IsChecked == true;
            removal.IsVisible = !panel.IsVisible && original != null;
            if (panel.IsVisible && picker.Children.Count == 0)
                AddSpellPicker(picker, selected, Refresh, sort, canCreate: true);
            Refresh();
        }

        enabled.IsCheckedChanged += (_, _) => Toggle();
        level.SelectionChanged += (_, _) => Refresh();
        ability.SelectionChanged += (_, _) => Refresh();
        challenge.SelectionChanged += (_, _) => Refresh();
        name.TextChanging += (_, _) => Refresh();
        foreach (var key in MonsterRules.AbilityNames)
            ((TextBox)_monsterFields[$"Ability:{key}"]).TextChanging += (_, _) => Refresh();
        foreach (var input in slots.Values) input.TextChanging += (_, _) => Refresh();
        Toggle();
        return Read;
    }
}
