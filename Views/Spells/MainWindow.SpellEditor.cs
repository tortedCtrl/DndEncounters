using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private const char ClassSeparator = ',';
    private const char CastingSeparator = ';';
    private static readonly int[] SpellLevels = Enumerable.Range(0, 10).ToArray();
    private static string SpellLevel(int level) => level == 0 ? "Заговор" : $"{level} уровень";

    internal static CollectionFields<HomebrewSpell> SpellFields(IEnumerable<HomebrewSpell> spells)
    {
        var fields = new CollectionFields<HomebrewSpell>(spells, s => s.Name, "Поиск по названию, школе или классу");
        fields.Text("Английское название", s => s.EnglishName, search: true);
        fields.Number("Уровень", s => s.Level, "По уровню", SpellLevel, spells.Select(s => s.Level).Distinct().Order().ToArray());
        fields.Text("Школа", s => s.School, SpellChoices.Schools, sort: "По школе", search: true);
        fields.Text("Класс и подкласс", s => s.Classes, search: true, separator: ClassSeparator);
        fields.Text("Время накладывания", s => s.CastingTime, separator: CastingSeparator);
        fields.Multiple("Компоненты",
            ("Вербальный", s => s.Verbal),
            ("Соматический", s => s.Somatic),
            ("Материальный", s => s.Materials is not null),
            ("Без компонентов", s => !s.Verbal && !s.Somatic && s.Materials is null));
        fields.Flag("Концентрация", "С концентрацией", "Без концентрации", s => s.Concentration);
        fields.Flag("Усиление", "С усилением", "Без усиления", s => s.Growth.Count != 0);
        fields.Flag("Ритуал", "Только ритуалы", "Без ритуалов", s => s.Ritual);
        return fields;
    }

    private Control SpellOptions(string? original, bool casting, out Func<string> read)
    {
        var choices = casting ? SpellChoices.CastingTimes : SpellChoices.Classes
            .Concat(_library.Classes.Select(c => c.Name).Where(name => !name.Contains(ClassSeparator)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var subclasses = SpellChoices.Subclasses.Concat(_library.Classes.SelectMany(c =>
                c.Subclasses.Select(s => $"{c.Name} — {s.Name}")).Where(name => !name.Contains(ClassSeparator)))
            .Except(choices, StringComparer.OrdinalIgnoreCase).ToArray();
        var separator = casting ? CastingSeparator : ClassSeparator;
        var (selected, other) = SpellChoices.Read(original,
            casting ? choices : choices.Concat(subclasses), separator);
        var root = new StackPanel { Spacing = 8 };
        var checks = new List<CheckBox>();
        var summary = new TextBlock { Foreground = MutedBrushValue, TextWrapping = TextWrapping.Wrap };
        void UpdateSummary()
        {
            summary.Text = string.Join(", ", checks.Skip(choices.Length)
                .Where(c => c.IsChecked == true).Select(c => c.Content));
            summary.IsVisible = summary.Text.Length > 0;
        }
        CheckBox Option(string name)
        {
            var check = new CheckBox { Content = name, IsChecked = selected.Contains(name) };
            checks.Add(check);
            return check;
        }
        var main = new WrapPanel { ItemSpacing = 18, LineSpacing = 4 };
        foreach (var choice in choices) main.Children.Add(Option(choice));
        root.Children.Add(Field(casting ? "Время накладывания" : "Классы", main, casting));
        if (!casting)
        {
            var search = Input("Поиск по классу или подклассу");
            var list = new WrapPanel { ItemSpacing = 10 };
            var empty = new TextBlock { Text = "Нет совпадений. Свой вариант можно вписать ниже.", IsVisible = false };
            foreach (var name in subclasses)
            {
                var check = Option(name);
                check.Width = 368;
                ToolTip.SetTip(check, name);
                check.IsCheckedChanged += (_, _) => UpdateSummary();
                list.Children.Add(check);
            }
            search.TextChanged += (_, _) =>
            {
                foreach (var check in list.Children.Cast<CheckBox>())
                    check.IsVisible = ((string)check.Content!).Contains(search.Text?.Trim() ?? "", StringComparison.CurrentCultureIgnoreCase);
                empty.IsVisible = !list.Children.Any(c => c.IsVisible);
            };
            var results = new ScrollViewer { Content = list, MaxHeight = 250 };
            root.Children.Add(Collapsible("Подклассы", new StackPanel { Spacing = 6, Children = { search, results, empty } }, expanded: false));
            root.Children.Add(summary);
            UpdateSummary();
        }
        var custom = Input(casting ? "Особое время или условие реакции" : "Другие классы и подклассы через запятую", other);
        root.Children.Add(custom);
        read = () =>
        {
            var values = checks.Where(c => c.IsChecked == true).Select(c => (string)c.Content!).ToList();
            var extra = custom.Text?.Trim() ?? "";
            if (selected.SetEquals(values) && extra == other) return original ?? "";
            if (extra.Length > 0) values.Add(extra);
            return string.Join($"{separator} ", values);
        };
        return root;
    }

    private void ShowSpellEditor(HomebrewSpell? existing)
    {
        var page = NewPage();
        AddSpellEditor(page, existing, spell => ShowSpellCollection(spell?.Id ?? existing?.Id));
        SetPage(page);
    }

    private void AddSpellEditor(StackPanel page, HomebrewSpell? existing, Action<HomebrewSpell?> finish, bool chosen = false)
    {
        if (existing == null && !chosen)
        {
            AddTemplateList(page, "Создание заклинания", SpellFields(_library.AllSpells),
                s => $"{s.Name} · {SpellLevel(s.Level)} · {s.School} · {(SpellBook2014.Cards.Contains(s) ? "D&D 2014" : "Homebrew")}",
                template =>
                {
                    page.Children.Clear();
                    AddSpellEditor(page, template, finish, chosen: true);
                    page.Children[0].BringIntoView();
                });
            page.Children.Insert(2, ActionButton("Отмена", () => finish(null)));
            return;
        }
        bool copy = chosen && existing != null;
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        page.Children.Add(Heading(existing is null || copy ? "Создать заклинание" : "Редактировать заклинание",
            "Homebrew · Поля со звёздочкой обязательны. Можно выбрать несколько классов и вариантов накладывания."));

        var name = Input("Название заклинания", text: copy ? existing!.Name + " (копия)" : existing?.Name);
        var level = Select(SpellLevels.Select(SpellLevel), "Уровень");
        level.SelectedIndex = existing?.Level ?? 0;
        var schools = SpellChoices.Schools;
        if (existing is not null && !schools.Contains(existing.School)) schools = [.. schools, existing.School];
        var school = Select(schools, "Выберите школу");
        school.SelectedItem = existing?.School;
        var basic = new StackPanel { Spacing = 14 };
        basic.Children.Add(FieldRow("2*,*,1.3*", Field("Название", name, true),
            Field("Уровень", level, true), Field("Школа магии", school, true)));
        basic.Children.Add(SpellOptions(existing?.Classes, false, out var classes));
        page.Children.Add(CardWithContent(basic));

        var casting = Section("Накладывание", "Условие реакции или особое время можно указать под списком.");
        var castingFields = (StackPanel)casting.Child!;
        castingFields.Children.Add(SpellOptions(existing?.CastingTime, true, out var time));
        var range = Input("60 футов, касание, на себя", text: existing?.Range);
        var duration = Input("Мгновенно, до 1 минуты", text: existing?.Duration);
        castingFields.Children.Add(FieldRow("*,*",
            Field("Дистанция", range, true), Field("Длительность", duration, true)));
        var ritual = new CheckBox { Content = "Ритуал", IsChecked = existing?.Ritual ?? false };
        var concentration = new CheckBox { Content = "Концентрация", IsChecked = existing?.Concentration ?? false };
        castingFields.Children.Add(new WrapPanel { ItemSpacing = 20, Children = { ritual, concentration } });

        var verbal = new CheckBox { Content = "Вербальный (В)", IsChecked = existing?.Verbal ?? false };
        var somatic = new CheckBox { Content = "Соматический (С)", IsChecked = existing?.Somatic ?? false };
        var material = new CheckBox { Content = "Материальный (М)", IsChecked = existing?.Materials is not null };
        castingFields.Children.Add(Field("Компоненты", new WrapPanel
        {
            ItemSpacing = 20, Children = { verbal, somatic, material }
        }));
        var materials = Input("Какие нужны материалы и сколько они стоят", text: existing?.Materials);
        var consumes = new CheckBox
        {
            Content = "Расходуются", IsChecked = existing?.ConsumesMaterials ?? false,
            VerticalAlignment = VerticalAlignment.Bottom
        };
        var materialRow = FieldRow("*,Auto", Field("Материалы и стоимость", materials, true), consumes);
        materialRow.IsVisible = material.IsChecked == true;
        material.IsCheckedChanged += (_, _) => materialRow.IsVisible = material.IsChecked == true;
        castingFields.Children.Add(materialRow);
        page.Children.Add(casting);

        var effect = Section("Эффект", "Укажите только те параметры, которые нужны вашему заклинанию.");
        var effectFields = (StackPanel)effect.Child!;
        var targeting = TargetFields(effectFields,existing?.Targeting);
        var target = Input("Одно видимое существо", text: existing?.Target);
        var area = Input("Сфера радиусом 10 футов", text: existing?.Area);
        var attack = Input("Дальнобойная атака или спасбросок Ловкости", text: existing?.AttackOrSave);
        var damage = Input("Например, половина при успехе", text: existing?.DamageOrHealing);
        effectFields.Children.Add(FieldRow("*,*", Field("Цель", target), Field("Область действия", area)));
        effectFields.Children.Add(FieldRow("*,*", Field("Атака или спасбросок", attack), Field("Урон или лечение · пояснение", damage)));
        var readRoll = AddSpellRollEditor(effectFields, existing?.Roll);
        var description = Input("Что происходит при накладывании заклинания?", multiline: true, text: existing?.Description);
        var scaling = Input("Как меняется эффект с уровнем персонажа или ячейки?", multiline: true, text: existing?.AtHigherLevels);
        var descriptionField = Field("Описание", description, true);
        var sources = DescriptionSources(descriptionField);
        var readConditions = AddEffectEditor(effectFields,existing?.TargetConditions,EffectScope.Conditions,sources);
        var readSelfCast = AddSelfEffects(effectFields, existing?.SelfCast, sources, existing is { BookId: > 0 } ? null : target, range);
        effectFields.Children.Add(descriptionField);
        effectFields.Children.Add(Field("На более высоких уровнях", scaling));
        var readGrowth = GrowthEditor(effectFields, existing, level, readRoll, readSelfCast);
        page.Children.Add(effect);
        var tables = new HomebrewMagicItem { Powers = existing?.Tables ?? [] };
        var readTables = AddArtifactEditor(page, tables, sources, spellTable: true);

        var status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#E58C7A") };
        page.Children.Add(status);
        var actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        actions.Children.Add(ActionButton("Сохранить", () => Save(false), primary: true));
        actions.Children.Add(ActionButton("Продолжить позже", () => Save(true)));
        actions.Children.Add(ActionButton("Отмена", () => finish(null)));
        page.Children.Add(actions);

        void Save(bool asDraft)
        {
            static string Value(TextBox box) => box.Text?.Trim() ?? "";
            var (roll, error) = readRoll();
            if (error != null)
            {
                status.Text = error;
                status.IsVisible = true;
                return;
            }
            readTables(tables);
            var spell = new HomebrewSpell
            {
                Tables = tables.Powers.Count == 0 ? null : tables.Powers,
                Id = copy ? Guid.NewGuid() : existing?.Id ?? Guid.NewGuid(),
                BookId = existing?.BookId ?? 0, Measures = existing == null ? [] : new(existing.Measures),
                Source = existing?.Source ?? "", SourceUrl = existing?.SourceUrl ?? "",
                EnglishName = existing?.EnglishName ?? "", OptionalClasses = existing?.OptionalClasses ?? "",
                AdditionalData = existing?.AdditionalData,
                Name = Value(name), Level = level.SelectedIndex, School = school.SelectedItem as string ?? "",
                Edition = existing?.Edition, Classes = classes(),
                CastingTime = time(), Range = Value(range), Duration = Value(duration),
                Ritual = ritual.IsChecked == true, Concentration = concentration.IsChecked == true,
                Verbal = verbal.IsChecked == true, Somatic = somatic.IsChecked == true,
                Materials = material.IsChecked == true ? Value(materials) : null,
                ConsumesMaterials = material.IsChecked == true && consumes.IsChecked == true,
                TargetConditions = readConditions(),
                Targeting = Value(target) == SelfCast.TargetName ? null : targeting(),
                Target = Value(target), SelfCast = readSelfCast(), Area = Value(area), AttackOrSave = Value(attack),
                DamageOrHealing = Value(damage), Roll = roll, Description = Value(description), AtHigherLevels = Value(scaling), Growth = readGrowth()
            };
            if (asDraft) { KeepDraft(spell); return; }
            try { _library.SaveSpell(spell); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
            {
                status.Text = $"Не удалось сохранить заклинание. {ex.Message}";
                status.IsVisible = true;
                return;
            }
            finish(spell);
        }
    }
}
