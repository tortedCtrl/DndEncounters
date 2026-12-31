using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private static readonly string[] ItemCategories =
        ["Волшебная палочка", "Доспех", "Жезл", "Зелье", "Кольцо", "Оружие", "Посох", "Свиток", "Чудесный предмет", "Щит", "Другое"];
    private static readonly string[] ItemRarities =
        ["Обычный", "Необычный", "Редкий", "Очень редкий", "Легендарный", "Артефакт", "Варьируется"];

    private static readonly string[] EquipmentCategories =
    [
        "Простое рукопашное оружие", "Простое дальнобойное оружие",
        "Воинское рукопашное оружие", "Воинское дальнобойное оружие",
        "Особое рукопашное оружие", "Особое дальнобойное оружие",
        "Лёгкий доспех", "Средний доспех", "Тяжёлый доспех", "Щит", "Боеприпасы",
        "Инструменты", "Набор снаряжения", "Склянка", "Ёмкость", "Расходный материал",
        "Приключенческое снаряжение", "Одежда", "Фокусировка", "Музыкальный инструмент",
        "Транспорт", "Торговый товар", "Другое"
    ];

    internal static CollectionFields<HomebrewMagicItem> MagicItemFields(IEnumerable<HomebrewMagicItem> items)
    {
        var fields = ItemFields(items, ItemCategories);
        fields.Search(m => m.EnglishName);
        fields.Search(m => m.Source);
        return fields;
    }

    internal static CollectionFields<HomebrewEquipment> EquipmentFields(IEnumerable<HomebrewEquipment> items)
    {
        var fields = ItemFields(items, EquipmentCategories);
        fields.Text("Владение", i => Equipment2014.Requirement(i) is { Length: > 0 } skill ? skill : "Не требуется", search: true);
        fields.Text("Свойства", i => i.Properties, separator: ',', search: true);
        fields.Text("Тип урона", i => i.Roll?.DamageType is { } type
            ? DamageTypes.All.First(t => t.Type == type).Name : "", search: true);
        return fields;
    }

    private static CollectionFields<T> ItemFields<T>(IEnumerable<T> items, string[] categories) where T : HomebrewItem
    {
        var fields = new CollectionFields<T>(items, i => i.Name, "Поиск по названию, типу или заклинанию", "По названию");
        fields.Text("Тип", i => i.Category, categories, sort: "По типу", search: true);
        fields.Ranked("Редкость", i => i.Rarity, ItemRarities, "По редкости");
        fields.Text("Базовый предмет", i => i.BaseItem, search: true);
        fields.Flag("Настройка", "Нужна настройка", "Без настройки", i => i.RequiresAttunement);
        fields.Flag("Заряды", "С зарядами", "Без зарядов", i => i.MaxCharges.HasValue);
        fields.Text("Заклинания", i => string.Join("\n", i.Spells.Select(s => s.Spell.Name)
            .Concat(i is HomebrewMagicItem m ? m.Powers.SelectMany(p=>p.Rows)
                .Select(r=>r?.Spell?.Name).OfType<string>() : [])), search: true, separator: '\n');
        return fields;
    }

    private Func<List<ChargedSpell>> AddChargedSpells(StackPanel page, List<ChargedSpell> original,
        Action<string, bool> description)
    {
        var selected = original.ToDictionary(s => s.Spell.Id, s => s.Spell);
        var costs = original.ToDictionary(s => s.Spell.Id, s => s.Cost.ToString());
        var section = Section("Заклинания за заряды",
            "Укажите максимум зарядов выше. Каждое применение расходует указанное число зарядов из общего запаса.");
        var body = (StackPanel)section.Child!;
        var rows = new StackPanel { Spacing = 8 };
        var picker = new StackPanel { Spacing = 8 };
        body.Children.Add(rows);
        body.Children.Add(Collapsible("Выбрать заклинания из библиотеки", picker, expanded: false));
        page.Children.Add(section);

        void Refresh()
        {
            rows.Children.Clear();
            description("Заклинания", selected.Count > 0);
            foreach (var spell in selected.Values)
            {
                costs.TryAdd(spell.Id, "1");
                var cost = Input("От 1", text: costs[spell.Id]);
                cost.TextChanging += (_, _) => costs[spell.Id] = cost.Text ?? "";
                var link = SpellLink(spell, $" · {SpellLevel(spell.Level)}");
                link.VerticalAlignment = VerticalAlignment.Center;
                rows.Children.Add(FieldRow("*,150", link, Field("Зарядов за раз", cost, true)));
            }
        }

        AddSpellPicker(picker, selected, Refresh, new SortState { Index = 1 });
        Refresh();
        return () => selected.Values.Select(s => new ChargedSpell(s, ParseInt(costs[s.Id]) ?? 0)).ToList();
    }

    private void CreateItem(Action<Guid?>? finish = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Создать предмет", "Выберите тип предмета, чтобы открыть нужные поля."));
        page.Children.Add(ActionButton("Снаряжение", () =>
            ShowItemEditor<HomebrewEquipment>(null, _library.SaveEquipment, finish ?? ShowEquipmentCollection)));
        page.Children.Add(ActionButton("Магический предмет", () =>
            ShowItemEditor<HomebrewMagicItem>(null, _library.SaveMagicItem, finish ?? ShowMagicItemCollection)));
        if (finish != null) page.Children.Add(ActionButton("Отмена", () => finish(null)));
        SetPage(page);
    }

    private void ShowMagicItemEditor(HomebrewMagicItem? existing) =>
        ShowItemEditor(existing, _library.SaveMagicItem, ShowMagicItemCollection);

    private void ShowEquipmentEditor(HomebrewEquipment? existing) =>
        ShowItemEditor(existing, _library.SaveEquipment, ShowEquipmentCollection);

    private void ShowItemEditor<T>(T? existing, Action<T> saveItem, Action<Guid?> collection, bool template = false) where T : HomebrewItem, new()
    {
        var equipment = typeof(T) == typeof(HomebrewEquipment);
        var gear = existing as HomebrewEquipment;
        var page = NewPage();
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var title = "предмет";
        page.Children.Add(Heading((existing is null || template ? "Создать " : "Редактировать ") + title,
            "Homebrew · Поля со звёздочкой обязательны."));
        if (!equipment && (existing == null || template))
        {
            var examples = ArtifactExamples.Create();
            var example = Select(examples.Select(e => e.Name), "Выберите пример артефакта");
            var confirm = ActionButton("Подтвердить замену", () =>
            {
                if (example.SelectedIndex < 0) return;
                ShowItemEditor((T)(HomebrewItem)examples[example.SelectedIndex],saveItem,collection,true);
            });
            var warning = HeroRow(confirm);
            warning.Children.Add(ActionButton("Отмена", () => warning.IsVisible = false));
            warning.IsVisible = false;
            var replace = ActionButton("Заменить черновик примером", () => warning.IsVisible = true);
            replace.IsEnabled = false;
            example.SelectionChanged += (_,_) =>
            {
                warning.IsVisible = false;
                replace.IsEnabled = example.SelectedIndex >= 0;
            };
            page.Children.Add(FieldRow("*,Auto",example,replace));
            page.Children.Add(warning);
        }

        ComboBox Choice(string[] options, string hint, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !options.Contains(value)) options = [.. options, value];
            var combo = Select(options, hint);
            combo.SelectedItem = value;
            return combo;
        }

        var name = Input("Название предмета", text: existing?.Name);
        var category = Choice(equipment ? EquipmentCategories : ItemCategories, "Выберите тип", existing?.Category);
        var rarity = Choice(ItemRarities, "Выберите редкость", existing?.Rarity ?? (equipment ? ItemRarities[0] : null));
        var baseItem = Input("Например, длинный меч", text: existing?.BaseItem);
        var weight = Input("Например, 3 фунта", text: existing?.Weight);
        var price = Input("Например, 100 зм", text: existing?.Price);
        var basic = new StackPanel { Spacing = 14 };
        basic.Children.Add(FieldRow(equipment ? "1.2*,1.7*,*" : "1.5*,1.2*,*", Field("Название", name, true), Field("Тип", category, true),
            Field("Редкость", rarity, !equipment)));
        basic.Children.Add(FieldRow("1.5*,1.2*,*", Field("Базовый предмет", baseItem), Field("Вес", weight), Field("Стоимость", price)));
        var proficiency = Input("Например, воинское оружие", text: gear?.RequiredProficiency);
        var properties = Input("Свойства через запятую", text: gear?.Properties);
        var range = Input("Например, 30/120 фт.", text: gear?.Range);
        var capacity = Input("Объём или масса", text: gear?.Capacity);
        var armor = Input("КД или бонус к КД", text: gear?.ArmorClass);
        if (equipment)
        {
            basic.Children.Add(Field("Владение · пусто для свободного использования, у инструментов по названию", proficiency));
            basic.Children.Add(Field("Свойства", properties));
            basic.Children.Add(FieldRow("*,*,*", Field("Дистанция", range), Field("Вместимость", capacity), Field("Класс доспеха", armor)));
        }
        var imagePath = existing?.ImagePath ?? "";
        var preview = new Image { Width = 110, Height = 90, Stretch = Stretch.Uniform };
        var images = new WrapPanel { ItemSpacing = 10 };
        var clearImage = new Button { Content = "Убрать изображение", Classes = { "quiet" } };
        clearImage.Click += (_, _) => SetImage("");
        images.Children.Add(preview);
        images.Children.Add(ActionButton("Выбрать изображение…", async () =>
        {
            var path = await PickImageFileAsync("Изображение предмета");
            if (path != null && ContentHost.Content == page.Tag) SetImage(path);
        }));
        images.Children.Add(clearImage);
        SetImage(imagePath);
        basic.Children.Add(images);
        page.Children.Add(CardWithContent(basic));

        var effects = new StackPanel { Spacing = 14 };
        var attune = new CheckBox { Content = "Требуется настройка", IsChecked = existing?.RequiresAttunement ?? false };
        var condition = Input("Например, только для волшебника", text: existing?.AttunementCondition);
        var requirements = Field("Условия настройки", condition);
        requirements.IsVisible = attune.IsChecked == true;
        attune.IsCheckedChanged += (_, _) => requirements.IsVisible = attune.IsChecked == true;
        var extra = equipment ? new StackPanel { Spacing = 12 } : effects;
        extra.Children.Add(attune);
        extra.Children.Add(requirements);
        var activation = Input("Действие, реакция, командное слово…", text: existing?.Activation);
        var charges = Input("Целое число", text: existing?.MaxCharges?.ToString());
        var recharge = Input("Например, 1к4 на рассвете", text: existing?.Recharge);
        extra.Children.Add(FieldRow("2*,*,1.5*", Field("Активация", activation),
            Field("Максимум зарядов", charges), Field("Восстановление зарядов", recharge)));
        var description = Input("Свойства, эффекты и ограничения предмета", multiline: true, text: existing?.Description);
        description.MinHeight = 150;
        var descriptionField = Field("Описание", description, !equipment);
        effects.Children.Add(descriptionField);
        page.Children.Add(CardWithContent(effects));
        Action<string, bool> sources = equipment ? (_, _) => { } : DescriptionSources(descriptionField);
        var readSpells = AddChargedSpells(equipment ? extra : page, existing?.Spells ?? [], sources);
        if (equipment)
            page.Children.Add(CardWithContent(Collapsible("Активация, настройка, заряды и заклинания", extra,
                expanded: gear != null && (gear.RequiresAttunement || gear.MaxCharges != null || !string.IsNullOrEmpty(gear.Activation)))));
        var readEffects = AddEffectEditor(page, existing?.Effects, EffectScope.Item, sources);
        var readPowers = equipment ? null : AddArtifactEditor(page, existing as HomebrewMagicItem, sources);
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap };
        page.Children.Add(_status);
        var actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        actions.Children.Add(ActionButton("Сохранить", () => Save(false), primary: true));
        actions.Children.Add(ActionButton("Продолжить позже", () => Save(true)));
        actions.Children.Add(ActionButton("Отмена", () => collection(template ? null : existing?.Id)));
        page.Children.Add(actions);
        SetPage(page);

        void SetImage(string path)
        {
            var bitmap = TryLoadBitmap(path);
            if (path.Length > 0 && bitmap == null && path != existing?.ImagePath)
            {
                ShowToast(new TextBlock { Text = "Не удалось открыть изображение." });
                return;
            }
            imagePath = path;
            preview.Source = bitmap;
            preview.IsVisible = bitmap != null;
            clearImage.IsVisible = path.Length > 0;
        }

        void Save(bool asDraft)
        {
            static string Value(TextBox input) => input.Text?.Trim() ?? "";
            var maximum = ParseInt(charges.Text);
            if (maximum == null && Value(charges).Length > 0)
            {
                ShowStatus("Введите целое число зарядов или оставьте поле пустым.", isError: true);
                return;
            }
            var item = new T
            {
                Roll = existing?.Roll,
                Id = existing?.Id ?? Guid.NewGuid(), AdditionalData = existing?.AdditionalData,
                Name = Value(name), Category = category.SelectedItem as string ?? "",
                Rarity = rarity.SelectedItem as string ?? "", BaseItem = Value(baseItem),
                Weight = Value(weight), Price = Value(price), RequiresAttunement = attune.IsChecked == true,
                AttunementCondition = attune.IsChecked == true ? Value(condition) : "",
                Activation = Value(activation), MaxCharges = maximum, Recharge = Value(recharge),
                Description = Value(description), ImagePath = imagePath, Spells = readSpells(), Effects = readEffects()
            };
            if (item is HomebrewEquipment draft)
            {
                draft.RequiredProficiency = Value(proficiency);
                draft.Properties = Value(properties);
                draft.Range = Value(range);
                draft.Capacity = Value(capacity);
                draft.ArmorClass = Value(armor);
            }
            if (item is HomebrewMagicItem magic) readPowers!(magic);
            if (asDraft) { KeepDraft(item); return; }
            if (item.ValidationError() is { } error) { ShowStatus(error, isError: true); return; }
            if (imagePath != existing?.ImagePath && Path.IsPathFullyQualified(imagePath))
            {
                var imported = ImportPickedImage(imagePath);
                if (imported == null) return;
                item.ImagePath = imported;
            }
            try { saveItem(item); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
            {
                ShowStatus($"Не удалось сохранить предмет. {ex.Message}", isError: true);
                return;
            }
            collection(item.Id);
        }
    }
}
