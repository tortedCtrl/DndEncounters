using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    internal static CollectionFields<HomebrewRace> RaceFields(IEnumerable<HomebrewRace> races)
    {
        var fields = new CollectionFields<HomebrewRace>(races, r => r.Name,
            "Поиск по названию, типу или языку", "По названию");
        fields.Text("Источник", r => r.Source ?? "Homebrew", search: true);
        fields.Text("Подраса", r => string.Join(";", r.Subraces.Select(v => v.Name)), search: true, separator: ';');
        fields.Text("Тип существа", r => r.CreatureType, sort: "По типу", search: true);
        fields.Text("Размер", r => r.Sizes, CreatureChoices.Sizes, separator: ',');
        fields.Number("Скорость", r => r.Speed, "По скорости", n => $"{n} фт.");
        fields.Flag("Тёмное зрение", "С тёмным зрением", "Без тёмного зрения", r => r.Darkvision.HasValue);
        fields.Text("Языки", r => OriginValues(r, SelfParameter.Language, r.Languages), search: true, separator: ',');
        fields.Text("Характеристики", r => OriginValues(r, SelfParameter.Ability, r.Abilities), separator: ',');
        return fields;
    }

    private void ShowRaceEditor(HomebrewRace? existing, Action<Guid?>? finish = null)
    {
        var page = NewPage();
        page.Children.Add(Heading(existing == null ? "Создать расу" : "Редактировать расу",
            "Homebrew · Поля со звёздочкой обязательны. Если игрок может выбрать размер, отметьте все доступные варианты."));
        var name = Input("Название расы", text: existing?.Name);
        var types = CreatureChoices.Types.AsEnumerable();
        if (existing != null && !types.Contains(existing.CreatureType)) types = types.Append(existing.CreatureType);
        var type = Select(types, "Выберите тип существа");
        type.SelectedItem = existing?.CreatureType;
        var lifespan = Input("Возраст и срок жизни", text: existing?.Lifespan);
        var basic = new StackPanel { Spacing = 14 };
        basic.Children.Add(FieldRow("1.5*,*,*", Field("Название", name, true),
            Field("Тип существа", type, true), Field("Продолжительность жизни", lifespan)));
        basic.Children.Add(OriginChoices("Размер", CreatureChoices.Sizes, existing?.Sizes, out var sizes, required: true));
        var speed = Input("Скорость ходьбы", text: existing?.Speed?.ToString());
        var movement = Input("Например, плавание 30 фт.", text: existing?.OtherMovement);
        var darkvision = Input("Пусто, если нет", text: existing?.Darkvision?.ToString());
        basic.Children.Add(FieldRow("*,2*,*", Field("Скорость, фт.", speed, true),
            Field("Другие виды движения", movement), Field("Тёмное зрение, фт.", darkvision)));
        page.Children.Add(CardWithContent(basic));

        var description = Input("Происхождение, облик и культура", multiline: true, text: existing?.Description);
        var traits = Input("Врождённые способности, владения, чувства и ограничения", multiline: true, text: existing?.Traits);
        var variants = Input("Названия вариантов и их отличия", multiline: true, text: existing?.Variants);
        var details = new StackPanel { Spacing = 14 };
        var descriptionField = Field("Описание", description, true);
        details.Children.Add(descriptionField);
        details.Children.Add(Field("Расовые особенности", traits));
        details.Children.Add(Field("Подрасы и варианты", variants));
        page.Children.Add(CardWithContent(details));

        var languages = Input("Языки через запятую", text: existing?.Languages);
        var alignment = Input("Типичное мировоззрение", text: existing?.Alignment);
        var increase = Input("Бонусы и условия выбора", text: existing?.AbilityIncrease);
        var classic = new StackPanel { Spacing = 12 };
        classic.Children.Add(FieldRow("*,*", Field("Языки", languages), Field("Мировоззрение", alignment)));
        classic.Children.Add(OriginChoices("Затронутые характеристики", MonsterRules.AbilityNames, existing?.Abilities, out var abilities));
        classic.Children.Add(Field("Изменение характеристик", increase));
        var hasClassic = existing != null && new[] { existing.Languages, existing.Alignment, existing.Abilities, existing.AbilityIncrease }
            .Any(value => !string.IsNullOrWhiteSpace(value));
        page.Children.Add(CardWithContent(Collapsible("Языки, мировоззрение и характеристики · 2014", classic, expanded: hasClassic)));

        var permanent = AddEffectEditor(page, existing?.PermanentEffects, EffectScope.Permanent, DescriptionSources(descriptionField));
        FinishOriginEditor(page, roll =>
        {
            var vision = ParseInt(darkvision.Text);
            if (vision == null && OriginText(darkvision).Length > 0)
                throw new ArgumentException("Введите дальность тёмного зрения целым числом или оставьте поле пустым.");
            var draft = new HomebrewRace
            {
                Id = existing?.Id ?? Guid.NewGuid(), AdditionalData = existing?.AdditionalData,
                Name = OriginText(name), CreatureType = type.SelectedItem as string ?? "", Sizes = sizes(),
                Lifespan = OriginText(lifespan), Speed = ParseInt(speed.Text), OtherMovement = OriginText(movement),
                Darkvision = vision, Description = OriginText(description), Traits = OriginText(traits),
                Variants = OriginText(variants), Languages = OriginText(languages), Alignment = OriginText(alignment),
                Abilities = abilities(), AbilityIncrease = OriginText(increase), PermanentEffects = permanent(), Roll = roll
            };
            _library.SaveRace(draft);
            return draft.Id;
        }, finish ?? ShowRaceCollection, existing);
    }
}
