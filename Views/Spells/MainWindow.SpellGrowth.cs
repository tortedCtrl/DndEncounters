using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private Func<List<SpellGrowth>> GrowthEditor(StackPanel fields, HomebrewSpell? spell, ComboBox level,
        Func<(SpellRoll? Roll, string? Error)> readRoll, Func<SelfCast?> readEffects)
    {
        var rows = new StackPanel { Spacing = 8 };
        var readers = new List<Func<SpellGrowth>>();
        List<SpellGrowth> Read() => readers.Select(read => read()).ToList();
        var note = EditorNote();
        note.Text = "Прибавки суммируются. Шаг 0 — один раз, 1 — каждый круг или уровень. " +
            "Выберите бросок или числовой эффект «На себя». Добавляются кости исходного вида.";
        void Add(SpellGrowth g)
        {
            var axis = Select(["Ячейка", "Уровень героя"], "Усиление");
            axis.SelectedIndex = g.BySlot ? 0 : 1;
            var start = Input("От", g.Start.ToString());
            var every = Input("Шаг", g.Every.ToString());
            var target = Select([], "Выберите эффект");
            List<SelfEffect> Effects() => readEffects()?.Effects ?? [];
            Guid? selected = g.Effect == 0 ? Guid.Empty : Effects().ElementAtOrDefault(g.Effect - 1)?.EditorRow;
            List<Guid> keys = [];
            void UpdateTargets()
            {
                var effects = Effects();
                var labels = effects.Select((e, i) => (e, i)).Where(x =>
                    SelfEffects.Parameters[x.e.Parameter].Input is EffectInput.Adjustment or EffectInput.Quantity).ToList();
                keys = labels.Select(x => x.e.EditorRow).Prepend(Guid.Empty).ToList();
                var previous = selected;
                target.ItemsSource = labels.Select(x => $"{x.i+1} · {SelfEffects.Parameters[x.e.Parameter].Title} {x.e.Choice}")
                    .Prepend("Бросок урона или лечения").ToList();
                target.SelectedIndex = previous.HasValue ? keys.IndexOf(previous.Value) : -1;
                selected = previous;
            }
            UpdateTargets();
            target.DropDownOpened += (_, _) => UpdateTargets();
            target.SelectionChanged += (_, _) =>
            {
                if (target.SelectedIndex >= 0 && target.SelectedIndex < keys.Count) selected = keys[target.SelectedIndex];
            };
            int Target()
            {
                if (selected == Guid.Empty) return 0;
                var index = Effects().FindIndex(e => e.EditorRow == selected);
                return index < 0 ? -1 : index + 1;
            }
            var metric = Input("Например, число целей или радиус в футах", g.Metric ?? "");
            var basis = Input("База", g.Base.ToString());
            var dice = Input("Кости", g.Dice.ToString());
            var extra = Input("Число", g.Bonus.ToString());
            SpellGrowth Get() => new(axis.SelectedIndex == 0, ParseInt(start.Text) ?? -1, ParseInt(every.Text) ?? -1,
                Target(), ParseInt(dice.Text) ?? -1, ParseInt(extra.Text) ?? -1,
                g.Metric == null ? null : metric.Text?.Trim() ?? "", ParseInt(basis.Text) ?? -1);
            readers.Add(Get);
            var remove = ActionButton("Убрать", () => { });
            var row = new StackPanel { Spacing = 6, Children = {
                FieldRow("*,2*", Field("Усиление", axis), g.Metric == null ? Field("Что меняется", target) : Field("Свой параметр", metric)),
                FieldRow("*,*,*,*,Auto", Field("От", start), Field("Шаг", every), g.Metric == null ? Field("+ костей", dice) : Field("База", basis), Field("+ число", extra), remove) } };
            remove.Click += (_, _) => { rows.Children.Remove(row); readers.Remove(Get); };
            rows.Children.Add(row);
        }
        foreach (var g in spell?.Growth ?? []) Add(g);
        var preview = EditorNote();
        var rank = Select(SpellLevels.Select(SpellLevel), "Ячейка");
        rank.SelectedIndex = level.SelectedIndex;
        var caster = Input("Уровень героя", "1");
        var show = ActionButton("Рассчитать", () =>
        {
            var (roll, error) = readRoll();
            var sample = new HomebrewSpell { Level = level.SelectedIndex, Target = SelfCast.TargetName,
                Roll = roll, SelfCast = readEffects(), Growth = Read() };
            int n = ParseInt(caster.Text) ?? 0;
            preview.Text = error ?? (sample.SelfCast == null ? null : SelfEffects.ValidationError(sample.SelfCast.Effects)) ??
                SpellScaling.Error(sample) ?? (n is < 1 or > 20 || rank.SelectedIndex < sample.Level ||
                    sample.Level == 0 && rank.SelectedIndex != 0 ? "Проверьте круг и уровень героя." : sample.At(rank.SelectedIndex, n).Preview());
        });
        var panel = new StackPanel { Spacing = 10, Children = { note, rows,
            HeroRow(ActionButton("+ По ячейке", () => Add(new(true, level.SelectedIndex + 1, 1, 0, 1, 0))),
                ActionButton("+ По уровню героя", () => Add(new(false, 5, 0, 0, 1, 0))),
                ActionButton("+ Свой параметр", () => Add(new(false, 5, 0, 0, 0, 1, "", 1))),
                ActionButton("+ Пороги 5, 11, 17", () => { foreach (int n in new[] { 5, 11, 17 }) Add(new(false, n, 0, 0, 1, 0)); })),
            FieldRow("*,*,Auto", Field("Проверить для ячейки", rank), Field("Уровень героя", caster), show), preview } };
        fields.Children.Add(Collapsible("Усиление заклинания", panel, readers.Count > 0));
        return Read;
    }
}
