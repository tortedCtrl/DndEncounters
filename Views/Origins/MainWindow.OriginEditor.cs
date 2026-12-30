using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private static readonly string[] FeatCategories =
        ["Без категории", "Происхождение", "Общая", "Боевой стиль", "Эпический дар", "Другая"];

    private static string OriginValues(CharacterOrigin origin, SelfParameter parameter, string text = "") =>
        string.Join(", ", (origin.PermanentEffects?.Effects ?? [])
            .Where(e => e.Parameter == parameter).Select(e => e.Choice).Prepend(text)
            .Where(value => !string.IsNullOrWhiteSpace(value)));

    private static void LanguageFilters<T>(CollectionFields<T> fields, Func<T,string> description) where T : CharacterOrigin
    {
        string Languages(T origin)
        {
            var names = origin.KnownLanguages != null ? string.Join(",",origin.KnownLanguages)
                : origin.Source == null ? description(origin) : "";
            var values = OriginValues(origin,SelfParameter.Language,names)
                .Split([',',';','\n'],StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => !x.Contains("выбор",StringComparison.OrdinalIgnoreCase) &&
                    !x.Contains("выберите",StringComparison.OrdinalIgnoreCase) && !x.Contains('.'))
                .Select(x => x.ToLowerInvariant() switch
                {
                    "дварфский" or "дварфийский" => "Дварфийский",
                    "бездны" or "язык бездны" => "Бездна",
                    _ => x
                });
            return string.Join(",",values);
        }
        fields.Text("Язык", Languages, search:true, separator:',');
        fields.Text("Язык на выбор", x => string.Join(",",x.LanguageOptions ?? []), search:true, separator:',');
    }

    internal static CollectionFields<HomebrewBackground> BackgroundFields(IEnumerable<HomebrewBackground> items)
    {
        var fields = new CollectionFields<HomebrewBackground>(items, b => b.Name,
            "Поиск по названию, навыку, владениям, черте или снаряжению", "По названию");
        fields.Text("Источник", b => b.Source ?? "Homebrew", search: true);
        fields.Text("Снаряжение", b => string.Join("\n", b.StartingEquipment.Select(i => i.Name).Append(b.Equipment)), search: true, separator: '\n');
        fields.Text("Навыки", b => OriginValues(b, SelfParameter.SkillProficiency, b.Skills), search: true, separator: ',');
        fields.Text("Инструменты", b => OriginValues(b, SelfParameter.ToolProficiency, b.Tools), search: true, separator: ',');
        LanguageFilters(fields,b => b.Languages);
        fields.Text("Характеристики", b => OriginValues(b, SelfParameter.Ability, b.Abilities), separator: ',');
        fields.Text("Черта", b => b.FeatName, sort: "По черте", search: true);
        return fields;
    }

    internal static CollectionFields<HomebrewFeat> FeatFields(IEnumerable<HomebrewFeat> items)
    {
        var fields = new CollectionFields<HomebrewFeat>(items, f => f.Name, "Поиск по названию или категории", "По названию");
        fields.Text("Источник", f => f.Source ?? "Homebrew", search: true);
        fields.Text("Категория", f => f.Category, FeatCategories, sort: "По категории", search: true);
        fields.Number("Минимальный уровень", f => f.MinimumLevel, "По уровню");
        fields.Text("Характеристики", f => OriginValues(f, SelfParameter.Ability, f.Abilities), separator: ',');
        fields.Flag("Повторный выбор", "Можно повторять", "Только один раз", f => f.Repeatable);
        return fields;
    }

    private Control OriginChoices(string title, IEnumerable<string> options, string? current, out Func<string> read, bool required = false)
    {
        var selected = (current ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var panel = new WrapPanel { ItemSpacing = 18, LineSpacing = 4 };
        foreach (var name in options.Concat(selected).Distinct(StringComparer.CurrentCultureIgnoreCase))
            panel.Children.Add(new CheckBox { Content = name, IsChecked = selected.Contains(name, StringComparer.CurrentCultureIgnoreCase) });
        read = () => string.Join(", ", panel.Children.Cast<CheckBox>().Where(c => c.IsChecked == true).Select(c => c.Content));
        return Field(title, panel, required);
    }

    private static string OriginText(TextBox box) => box.Text?.Trim() ?? "";

    private void ShowBackgroundEditor(HomebrewBackground? existing, Action<Guid?>? finish = null)
    {
        var page = NewPage();
        page.Children.Add(Heading(existing == null ? "Создать предысторию" : "Редактировать предысторию",
            "Homebrew · Заполните обязательные поля со звёздочкой и те разделы, которые нужны в вашей игре."));
        var name = Input("Название предыстории", text: existing?.Name);
        var description = Input("Кем был персонаж до начала приключений?", multiline: true, text: existing?.Description);
        var basic = new StackPanel { Spacing = 12 };
        basic.Children.Add(Field("Название", name, true));
        var descriptionField = Field("Описание", description, true);
        basic.Children.Add(descriptionField);
        page.Children.Add(CardWithContent(basic));

        var proficiencies = Section("Владения и снаряжение", "Отметьте навыки. Несколько инструментов или языков разделяйте запятыми.");
        var body = (StackPanel)proficiencies.Child!;
        body.Children.Add(OriginChoices("Навыки", MonsterRules.SkillAbilities.Keys.Order(), existing?.Skills, out var skills));
        var tools = Input("Например, инструменты картографа", text: existing?.Tools);
        var languages = Input("Названия языков через запятую", text: existing?.Languages);
        body.Children.Add(FieldRow("*,*", Field("Инструменты", tools), Field("Языки", languages)));
        var equipment = Input("Начальные предметы, деньги и варианты выбора", multiline: true, text: existing?.Equipment);
        body.Children.Add(Field("Снаряжение", equipment));
        var startingEquipment = AddStartingEquipment(body, existing?.StartingEquipment ?? []);
        page.Children.Add(proficiencies);

        var feature = Input("Название и действие умения предыстории", multiline: true, text: existing?.Feature);
        var personality = Input("Черты характера, идеалы, привязанности и слабости", multiline: true, text: existing?.Personality);
        var classic = new StackPanel { Spacing = 12 };
        classic.Children.Add(Field("Умение предыстории", feature));
        classic.Children.Add(Field("Особенности личности", personality));
        page.Children.Add(CardWithContent(Collapsible("Умение и личность · 2014", classic,
            expanded: !string.IsNullOrEmpty(existing?.Feature) || !string.IsNullOrEmpty(existing?.Personality))));

        var modern = new StackPanel { Spacing = 12 };
        modern.Children.Add(OriginChoices("Характеристики на выбор", MonsterRules.AbilityNames, existing?.Abilities, out var abilities));
        var feat = Input("Название черты", text: existing?.FeatName);
        modern.Children.Add(Field("Черта происхождения", feat));
        if (_library.Feats.Count > 0)
        {
            var picker = Select(_library.Feats.Select(f => f.Name).Distinct().Order(), "Вставить название из коллекции черт");
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedItem is string value) feat.Text = value;
                picker.SelectedIndex = -1;
            };
            modern.Children.Add(picker);
        }
        page.Children.Add(CardWithContent(Collapsible("Характеристики и черта · 2024", modern,
            expanded: !string.IsNullOrEmpty(existing?.Abilities) || !string.IsNullOrEmpty(existing?.FeatName))));

        var permanent = AddEffectEditor(page, existing?.PermanentEffects, EffectScope.Permanent, DescriptionSources(descriptionField));
        FinishOriginEditor(page, () =>
        {
            var draft = new HomebrewBackground
            {
                Id = existing?.Id ?? Guid.NewGuid(), AdditionalData = existing?.AdditionalData,
                Name = OriginText(name), Description = OriginText(description), Skills = skills(),
                Tools = OriginText(tools), Languages = OriginText(languages), Equipment = OriginText(equipment),
                StartingEquipment = startingEquipment(),
                Feature = OriginText(feature), Personality = OriginText(personality),
                Abilities = abilities(), FeatName = OriginText(feat), PermanentEffects = permanent()
            };
            _library.SaveBackground(draft);
            return draft.Id;
        }, finish ?? ShowBackgroundCollection, existing?.Id);
    }

    private void ShowFeatEditor(HomebrewFeat? existing, Action<Guid?>? finish = null)
    {
        var page = NewPage();
        page.Children.Add(Heading(existing == null ? "Создать черту" : "Редактировать черту",
            "Homebrew · Уровень и другие требования можно оставить пустыми. Описание можно составить из эффектов."));
        var name = Input("Название черты", text: existing?.Name);
        var category = Select(FeatCategories.Concat([existing?.Category ?? FeatCategories[0]]).Distinct(), "Категория");
        category.SelectedItem = existing?.Category ?? FeatCategories[0];
        var level = Input("От 1 до 20", text: existing?.MinimumLevel?.ToString());
        var requirements = Input("Класс, владение, значение характеристики или другое условие", text: existing?.Prerequisites);
        var repeatable = new CheckBox { Content = "Можно брать несколько раз", IsChecked = existing?.Repeatable ?? false };
        var basic = new StackPanel { Spacing = 14 };
        basic.Children.Add(FieldRow("2*,1.4*,*", Field("Название", name, true), Field("Категория", category), Field("Минимальный уровень", level)));
        basic.Children.Add(Field("Другие требования", requirements));
        basic.Children.Add(repeatable);
        page.Children.Add(CardWithContent(basic));
        var effects = new StackPanel { Spacing = 12 };
        effects.Children.Add(OriginChoices("Затронутые характеристики", MonsterRules.AbilityNames, existing?.Abilities, out var abilities));
        var increase = Input("Например, +1 к одной из отмеченных характеристик", text: existing?.AbilityIncrease);
        effects.Children.Add(Field("Изменение характеристик", increase));
        var description = Input("Преимущества, условия применения и ограничения", multiline: true, text: existing?.Description);
        description.MinHeight = 160;
        var descriptionField = Field("Описание", description, true);
        effects.Children.Add(descriptionField);
        page.Children.Add(CardWithContent(effects));
        var sources = DescriptionSources(descriptionField);
        var permanent = AddEffectEditor(page, existing?.PermanentEffects, EffectScope.Permanent, sources);
        var self = AddSelfEffects(page, existing?.SelfCast, sources);
        FinishOriginEditor(page, () =>
        {
            var minimum = ParseInt(level.Text);
            if (minimum == null && OriginText(level).Length > 0)
                throw new ArgumentException("Введите целое число от 1 до 20 или оставьте уровень пустым.");
            var draft = new HomebrewFeat
            {
                Id = existing?.Id ?? Guid.NewGuid(), AdditionalData = existing?.AdditionalData,
                Name = OriginText(name), Category = category.SelectedItem as string ?? FeatCategories[0],
                MinimumLevel = minimum, Prerequisites = OriginText(requirements), Repeatable = repeatable.IsChecked == true,
                Abilities = abilities(), AbilityIncrease = OriginText(increase), Description = OriginText(description),
                PermanentEffects = permanent(), SelfCast = self()
            };
            _library.SaveFeat(draft);
            return draft.Id;
        }, finish ?? ShowFeatCollection, existing?.Id);
    }

    private void FinishOriginEditor(StackPanel page, Func<Guid> save, Action<Guid?> collection, Guid? original)
    {
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap };
        page.Children.Add(_status);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(ActionButton("Сохранить", () =>
        {
            Guid id;
            try { id = save(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
            {
                ShowStatus($"Не удалось сохранить карточку. {ex.Message}", isError: true);
                return;
            }
            collection(id);
        }, primary: true));
        actions.Children.Add(ActionButton("Отмена", () => collection(original)));
        page.Children.Add(actions);
        SetPage(page);
    }
}
