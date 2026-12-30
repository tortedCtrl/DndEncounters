using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Action<string, bool> DescriptionSources(StackPanel field)
    {
        var sources = new HashSet<string>();
        return (source, enabled) =>
        {
            var required = sources.Count == 0;
            if (enabled) sources.Add(source);
            else sources.Remove(source);
            if (required != (sources.Count == 0)) field.Children[0] = Label("Описание", sources.Count == 0);
        };
    }

    private Func<SelfCast?> AddSelfEffects(StackPanel parent, SelfCast? original,
        Action<string, bool> description, TextBox? target = null, TextBox? range = null)
    {
        var self = new CheckBox { Content = SelfCast.TargetName, IsChecked = original != null };
        var warning = EditorNote();
        warning.Text = "При сохранении эффекты на себя будут удалены. Верните галочку, чтобы оставить их.";
        parent.Children.Add(new WrapPanel { ItemSpacing = 18, Children = { self, warning } });
        var read = AddEffectEditor(parent, original, EffectScope.Self, description, self);
        var otherTarget = original == null ? target?.Text : "";
        var filledRange = false;
        void Toggle()
        {
            warning.IsVisible = self.IsChecked != true && original?.Effects.Count > 0;
            if (target == null || range == null) return;
            target.IsReadOnly = self.IsChecked == true;
            if (target.IsReadOnly)
            {
                if (target.Text != SelfCast.TargetName) otherTarget = target.Text;
                target.Text = SelfCast.TargetName;
                filledRange = string.IsNullOrWhiteSpace(range.Text);
                if (filledRange) range.Text = SelfCast.TargetName;
            }
            else
            {
                target.Text = otherTarget;
                if (filledRange && range.Text == SelfCast.TargetName) range.Text = "";
            }
        }
        self.IsCheckedChanged += (_, _) => Toggle();
        Toggle();
        return () => read() is { } set ? new SelfCast(set.IncludeInDescription, set.Effects) : null;
    }

    private Func<EffectSet?> AddEffectEditor(StackPanel parent, EffectSet? original, EffectScope scope,
        Action<string, bool> description, CheckBox? self = null)
    {
        var (heading, help) = scope switch
        {
            EffectScope.Outcome => ("Эффекты результата", "Эффекты на цель применяются вручную. Для состояний можно выбрать получателя отдельно."),
            EffectScope.Permanent => ("Постоянные эффекты", "Для листа персонажа. Текстовые поля выше не создают эффектов. Добавляйте каждый язык или владение отдельно."),
            EffectScope.Item => ("Эффекты предмета", "Выберите условие для каждого эффекта. Если нужна настройка, она обязательна для всех эффектов."),
            _ => ("Эффекты на себя", "При использовании. Эффекты применяются в листе персонажа.")
        };
        var include = new CheckBox { Content = "Добавлять в описание", IsChecked = original?.IncludeInDescription ?? self == null };
        var body = new StackPanel { Spacing = 12 };
        var builder = CardWithContent(body);
        parent.Children.Add(builder);
        body.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeight.SemiBold, FontSize = 16 });
        var hint = EditorNote();
        hint.Text = help;
        body.Children.Add(hint);
        var rows = new StackPanel { Spacing = 10 };
        var readers = new List<Func<SelfEffect?>>();
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
        body.Children.Add(rows);
        var parameters = SelfEffects.Parameters.Keys
            .Where(p => scope != EffectScope.Permanent || !SelfEffects.RequiresActivation(p)).ToArray();
        string ParameterTitle(SelfParameter key) => (scope,key) switch
        {
            (EffectScope.Outcome,SelfParameter.Damage) => "Урон",
            (EffectScope.Outcome,SelfParameter.Healing) => "Лечение",
            _ => SelfEffects.Parameters[key].Title
        };
        var parameter = Select(parameters.Select(ParameterTitle), "Параметр");
        parameter.SelectedIndex = scope == EffectScope.Permanent ? Array.IndexOf(parameters, SelfParameter.Ability) : 0;
        var add = ActionButton("+ Добавить эффект", () =>
        {
            if (parameter.SelectedIndex >= 0) AddRow(parameters[parameter.SelectedIndex], null);
        });
        body.Children.Add(FieldRow("*,Auto", parameter, add));
        if (scope != EffectScope.Outcome) body.Children.Add(include);
        body.Children.Add(preview);

        EffectSet? Read()
        {
            if (self != null && self.IsChecked != true) return null;
            var effects = readers.Select(read => read()).OfType<SelfEffect>().ToList();
            return self == null && effects.Count == 0 ? null : new EffectSet(include.IsChecked == true, effects);
        }

        void Refresh()
        {
            var effects = Read()?.Effects;
            var active = effects is { Count: > 0 };
            builder.IsVisible = self == null || self.IsChecked == true;
            include.IsEnabled = active;
            description(heading, active && include.IsChecked == true);
            preview.IsVisible = active;
            if (effects is not { Count: > 0 }) return;
            var error = SelfEffects.ValidationError(effects, scope);
            preview.Foreground = error == null ? ThemeBrush("TextBrush") : Brush.Parse("#E58C7A");
            preview.Text = error ?? (include.IsChecked == true ? "" : "Только в конструкторе · ") + SelfEffects.Describe(effects, heading, scope == EffectScope.Outcome);
        }

        void AddRow(SelfParameter key, SelfEffect? saved)
        {
            var title = ParameterTitle(key);
            var row = new StackPanel { Spacing = 8 };
            Func<SelfEffect?> reader = null!;
            var remove = Trash($"Удалить эффект «{title}»", () =>
            {
                rows.Children.Remove(row);
                readers.Remove(reader);
                Refresh();
            });
            row.Children.Add(FieldRow("*,Auto", new TextBlock
            {
                Text = title, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center
            }, remove));
            var triggers = SelfEffects.Triggers.Keys
                .Where(t => !SelfEffects.RequiresActivation(key) || t == ItemTrigger.Activated).ToArray();
            ComboBox? when = null;
            if (scope == EffectScope.Item)
            {
                when = Select(triggers.Select(t => SelfEffects.Triggers[t]), "Условие действия");
                when.SelectedIndex = Array.IndexOf(triggers, saved?.When ?? triggers[0]);
                when.SelectionChanged += (_, _) => Refresh();
                row.Children.Add(Field("Когда действует", when));
            }
            ComboBox? recipient = null;
            if (scope == EffectScope.Outcome && key is SelfParameter.GainCondition or SelfParameter.RemoveCondition)
            {
                recipient = Select(["Как у результата","На себя","Цель"],"На кого действует состояние");
                recipient.SelectedIndex = saved?.OnTarget switch { false => 1, true => 2, _ => 0 };
                recipient.SelectionChanged += (_,_) => Refresh();
                row.Children.Add(Field("На кого действует состояние",recipient));
            }
            var rowId = Guid.NewGuid();
            var read = AddEffectInputs(row, key, saved, Refresh);
            reader = () => read() with
            {
                EditorRow = rowId,
                OnTarget = recipient?.SelectedIndex switch { 1 => false, 2 => true, _ => null },
                When = when?.SelectedIndex >= 0 ? triggers[when.SelectedIndex] : null
            };
            readers.Add(reader);
            rows.Children.Add(row);
            if (saved == null)
            {
                Refresh();
                Dispatcher.UIThread.Post(() => row.BringIntoView(), DispatcherPriority.Loaded);
            }
        }

        if (original != null)
            foreach (var effect in original.Effects) AddRow(effect.Parameter, effect);
        if (self != null) self.IsCheckedChanged += (_, _) => Refresh();
        include.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
        return Read;
    }

    private Func<SelfEffect> AddEffectInputs(StackPanel row, SelfParameter key, SelfEffect? saved, Action refresh)
    {
        var spec = SelfEffects.Parameters[key];
        Func<T[]> Multiple<T>(IEnumerable<(T Value, string Name)> choices, T[]? selected)
        {
            var options = new WrapPanel { ItemSpacing = 16, LineSpacing = 4 };
            var checks = new List<(T Value, CheckBox Box)>();
            foreach (var (value, name) in choices)
            {
                var check = new CheckBox { Content = name, IsChecked = selected?.Contains(value) == true };
                check.IsCheckedChanged += (_, _) => refresh();
                options.Children.Add(check);
                checks.Add((value, check));
            }
            row.Children.Add(options);
            return () => checks.Where(c => c.Box.IsChecked == true).Select(c => c.Value).ToArray();
        }
        if (spec.Input == EffectInput.Protection)
        {
            var read = Multiple(DamageTypes.All, saved?.DamageTypes);
            return () => new SelfEffect { Parameter = key, DamageTypes = read() };
        }
        if (spec.Input == EffectInput.Conditions)
        {
            var read = Multiple(CreatureChoices.Conditions.Select(name => (name, name)), saved?.Conditions);
            return () => new SelfEffect { Parameter = key, Conditions = read() };
        }

        ComboBox Choice(IEnumerable<string> options, string label, int index)
        {
            var box = Select(options, label);
            box.SelectedIndex = Math.Max(0, index);
            box.SelectionChanged += (_, _) => refresh();
            return box;
        }

        Func<string?> readChoice = () => null;
        if (spec.Choices is { } choices)
        {
            var choice = Choice(choices, spec.Title, Array.IndexOf(choices, saved?.Choice));
            row.Children.Add(choice);
            readChoice = () => choice.SelectedItem as string;
            if (spec.Input == EffectInput.Choice)
                return () => new SelfEffect { Parameter = key, Choice = readChoice() };
        }
        else if (key == SelfParameter.Custom || spec.Input == EffectInput.Named)
        {
            var name = Input(key == SelfParameter.Custom ? "Название параметра" : "Введите название", text: saved?.Choice);
            row.Children.Add(name);
            name.TextChanging += (_, _) => refresh();
            readChoice = () => name.Text?.Trim();
            if (spec.Input == EffectInput.Named)
                return () => new SelfEffect { Parameter = key, Choice = readChoice() };
        }

        var fields = new List<Control>();
        Func<SelfOperation> readOperation = () => SelfOperation.None;
        if (spec.Input == EffectInput.Adjustment)
        {
            var initial = saved?.Operation ?? (key == SelfParameter.ArmorClass ? SelfOperation.Set : SelfOperation.Increase);
            (SelfOperation Value, string Label)[] actions =
            [
                (SelfOperation.Set, "Установить"), (SelfOperation.Increase, "Увеличить на"),
                (SelfOperation.Decrease, "Уменьшить на")
            ];
            var operation = Choice(actions.Select(a => a.Label), "Действие", Array.FindIndex(actions, a => a.Value == initial));
            readOperation = () => operation.SelectedIndex < 0 ? SelfOperation.None : actions[operation.SelectedIndex].Value;
            fields.Add(Field("Действие", operation));
        }
        var amount = Input("15 или 2к6 + 3", text: saved?.Amount is { } value ? SelfEffects.AmountText(value) : "");
        amount.TextChanging += (_, _) => refresh();
        fields.Add(Field("Значение", amount, true));
        var modifier = Choice(["Без модификатора", .. MonsterRules.AbilityNames], "Модификатор",
            Array.IndexOf(MonsterRules.AbilityNames, saved?.Amount?.Modifier) + 1);
        fields.Add(Field("Модификатор", modifier));
        ComboBox? damage = null;
        if (key is SelfParameter.Damage or SelfParameter.DamageBonus)
        {
            var index = saved?.DamageTypes is [var type] ? DamageTypes.All.Select(d => d.Type).ToList().IndexOf(type) + 1 : 0;
            damage = Choice(["Без типа", .. DamageTypes.All.Select(d => d.Name)], "Тип урона", index);
            fields.Add(Field("Тип урона", damage));
        }
        row.Children.Add(FieldRow(string.Join(",", fields.Select(_ => "*")), fields.ToArray()));
        return () => new SelfEffect
        {
            Parameter = key, Choice = readChoice(),
            Operation = readOperation(),
            Amount = SelfEffects.ParseAmount(amount.Text, modifier.SelectedIndex > 0 ? modifier.SelectedItem as string : null),
            DamageTypes = damage?.SelectedIndex > 0 ? [DamageTypes.All[damage.SelectedIndex - 1].Type] : []
        };
    }
}
