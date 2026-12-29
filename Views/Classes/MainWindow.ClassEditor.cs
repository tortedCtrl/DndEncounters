using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private static readonly string[] MagicLabels =
        ["Без ячеек", "Полная", "Половинная", "Третья часть", "Магия договора", "Магия изобретателя"];
    private static readonly int[] HitDice = [4, 6, 8, 10, 12, 20];

    internal static CollectionFields<ClassProfile> LibraryClassFields()
    {
        var fields = new CollectionFields<ClassProfile>(ClassRules2014.Profiles.Where(p => p.SubclassLevels.Length > 0),
            p => p.Name, "Поиск по классу, подклассу или характеристике магии", "По названию");
        fields.Text("Подкласс", p => string.Join("\n", ClassCatalog.Articles.Single(a => a.Profile == p)
            .Subclasses.Select(s => s.Name)), search: true, separator: '\n');
        fields.Number("Кость хитов", p => p.HitDie, "По кости хитов", n => $"к{n}");
        fields.Text("Магия", p => MagicLabels[(int)p.Magic]);
        fields.Text("Характеристика магии", p => p.CastingAbility, search: true);
        fields.Number("Выбор подкласса", p => p.SubclassLevels[0], "По уровню выбора подкласса", n => $"{n}-й уровень");
        return fields;
    }

    internal static CollectionFields<(HomebrewClass Owner, HomebrewSubclass Sub)> SubclassFields(IEnumerable<HomebrewClass> classes)
    {
        var items = classes.SelectMany(c => c.Subclasses.Select(s => (Owner: c, Sub: s)));
        var fields = new CollectionFields<(HomebrewClass Owner, HomebrewSubclass Sub)>(items, x => x.Sub.Name,
            "Поиск по подклассу, классу или источнику", "По названию");
        fields.Text("Класс", x => x.Owner.Name, sort: "По классу", search: true);
        fields.Text("Источник", x => x.Sub.Source, search: true);
        return fields;
    }

    internal static CollectionFields<HomebrewClass> ClassFields(IEnumerable<HomebrewClass> items)
    {
        var fields = new CollectionFields<HomebrewClass>(items, c => c.Name,
            "Поиск по названию, типу, подклассу или источнику", "По названию");
        fields.Text("Тип класса", c => c.Profile, sort: "По типу", search: true);
        fields.Number("Кость хитов", c => c.EffectiveDie, "По кости хитов", n => $"к{n}");
        fields.Text("Магия", c => MagicLabels[(int)c.EffectiveMagic]);
        fields.Text("Спасброски", c => c.Saves, separator: ',');
        fields.Text("Подкласс", c => string.Join("\n", c.Subclasses.Select(s => s.Name)), search: true, separator: '\n');
        fields.Text("Источник", c => c.Source, search: true);
        return fields;
    }

    private ComboBox MagicChoice(ClassMagic? current, string automatic)
    {
        var choice = Select([automatic, .. MagicLabels], "Развитие магии");
        choice.SelectedIndex = current.HasValue ? (int)current.Value + 1 : 0;
        return choice;
    }

    private static ClassMagic? ReadMagic(ComboBox choice) =>
        choice.SelectedIndex > 0 ? (ClassMagic)(choice.SelectedIndex - 1) : null;

    private void ShowClassEditor(HomebrewClass? existing, bool addSubclass = false, Guid? focusSubclass = null, Action<Guid?>? finish = null)
    {
        var draft = existing ?? new HomebrewClass();
        var page = NewPage();
        page.Children.Add(Heading(existing == null ? "Создать класс" : "Редактировать класс",
            "Homebrew · D&D 2014 · Образец даёт подсказки для одного класса. Свои значения имеют приоритет."));
        var name = Input("Название класса", draft.Name);
        var source = Input("Автор, книга и страница", draft.Source);
        var profile = Select(ClassRules2014.Profiles.Select(p => p.Name), "Образец");
        profile.SelectedItem = draft.Profile;
        ClassProfile Profile() => ClassRules2014.Profiles[Math.Max(0, profile.SelectedIndex)];
        var die = Select(["По образцу", .. HitDice.Select(n => $"к{n}")], "Кость хитов");
        die.SelectedIndex = Array.IndexOf(HitDice, draft.HitDie ?? 0) + 1;
        int? Die() => die.SelectedIndex > 0 ? HitDice[die.SelectedIndex - 1] : null;
        var magic = MagicChoice(draft.Magic, "По образцу");
        var ability = Input("", draft.CastingAbility);
        var note = EditorNote();
        var description = Input("Роль в группе, история и особенности", true, draft.Description);
        var basic = new StackPanel { Spacing = 12 };
        basic.Children.Add(FieldRow("*,*,*", Field("Название", name, true), Field("Тип класса · образец", profile), Field("Источник", source)));
        basic.Children.Add(FieldRow("*,*,*", Field("Кость хитов", die, true), Field("Магия", magic), Field("Характеристика магии", ability)));
        basic.Children.Add(note);
        basic.Children.Add(Field("Описание", description, true));
        page.Children.Add(CardWithContent(basic));

        var armor = Input("Доспехи и щиты", draft.Armor);
        var weapons = Input("Группы и виды оружия", draft.Weapons);
        var tools = Input("Инструменты на выбор", draft.Tools);
        var skills = Input("Сколько навыков выбрать и из какого списка", draft.Skills);
        var equipment = Input("Наборы на выбор, альтернативное золото", true, draft.Equipment);
        var casting = Input("Подготовка, список заклинаний, ритуалы, фокусировка и восстановление ячеек", true, draft.Spellcasting);
        var multiclass = Input("Требования и дополнительные владения", true, draft.Multiclass);
        var details = new StackPanel { Spacing = 12 };
        details.Children.Add(OriginChoices("Основные характеристики", MonsterRules.AbilityNames, draft.Abilities, out var abilities));
        details.Children.Add(OriginChoices("Владение спасбросками", MonsterRules.AbilityNames, draft.Saves, out var saves));
        details.Children.Add(FieldRow("*,*,*", Field("Доспехи", armor), Field("Оружие", weapons), Field("Инструменты", tools)));
        details.Children.Add(Field("Навыки", skills));
        details.Children.Add(Field("Начальное снаряжение", equipment));
        details.Children.Add(Field("Использование заклинаний", casting));
        details.Children.Add(Field("Мультиклассирование", multiclass));
        page.Children.Add(CardWithContent(Collapsible("Характеристики, владения, снаряжение и магия", details, false)));

        var refresh = new List<Action>();
        var levels = ProgressionEditor(draft.Levels, Profile, () => ReadMagic(magic) ?? Profile().Magic,
            false, out var readLevels, out var updateLevels);
        refresh.Add(updateLevels);
        page.Children.Add(CardWithContent(Collapsible("Развитие класса · уровни 1–20", levels)));

        var title = Input("Например, школа, домен или происхождение", draft.SubclassTitle);
        var subclasses = new StackPanel { Spacing = 12 };
        subclasses.Children.Add(Field("Как называются подклассы", title));
        var readers = new List<Func<HomebrewSubclass?>>();
        void AddSubclass(HomebrewSubclass s, bool open)
        {
            var subName = Input("Название подкласса", s.Name);
            var subSource = Input("Автор, книга и страница", s.Source);
            var subMagic = MagicChoice(s.Magic, "Тип магии класса");
            var subDescription = Input("Особенности, условия выбора и дополнительные заклинания", true, s.Description);
            var body = new StackPanel { Spacing = 10 };
            body.Children.Add(FieldRow("*,*,*", Field("Название подкласса", subName, true),
                Field("Источник", subSource), Field("Магия подкласса", subMagic)));
            body.Children.Add(Field("Описание подкласса", subDescription));
            body.Children.Add(ProgressionEditor(s.Levels, Profile, () => ReadMagic(subMagic) ?? ReadMagic(magic) ?? Profile().Magic,
                true, out var read, out var update));
            refresh.Add(update);
            subMagic.SelectionChanged += (_, _) => update();
            var header = new TextBlock { FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
            void Rename() => header.Text = OriginText(subName) is { Length: > 0 } text ? text : "Новый подкласс";
            Rename();
            subName.TextChanging += (_, _) => Rename();
            var panel = new Expander
            {
                Header = header, Content = body, IsExpanded = open,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
            };
            var undo = ActionButton("Вернуть подкласс", () => panel.IsVisible = true);
            undo.IsVisible = false;
            undo.Click += (_, _) => undo.IsVisible = false;
            body.Children.Add(ActionButton("Убрать подкласс", () =>
            {
                panel.IsVisible = false;
                undo.Content = $"Вернуть подкласс «{header.Text}»";
                undo.IsVisible = true;
            }));
            subclasses.Children.Add(panel);
            subclasses.Children.Add(undo);
            readers.Add(() => panel.IsVisible ? new HomebrewSubclass
            {
                Id = s.Id, Name = OriginText(subName), Source = OriginText(subSource), Description = OriginText(subDescription),
                Magic = ReadMagic(subMagic), Levels = read(), AdditionalData = s.AdditionalData
            } : null);
            if (open)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_pageScroll is not { } scroll || panel.TranslatePoint(default, scroll) is not { } position) return;
                    scroll.Offset = new Vector(0, scroll.Offset.Y + position.Y - 12);
                    subName.Focus();
                }, DispatcherPriority.Loaded);
            }
        }
        foreach (var s in draft.Subclasses) AddSubclass(s, s.Id == focusSubclass);
        if (addSubclass) AddSubclass(new(), true);
        page.Children.Add(CardWithContent(subclasses));
        page.Children.Add(ActionButton("+ Добавить подкласс", () => AddSubclass(new(), true)));

        void Update()
        {
            var p = Profile();
            var d = Die() ?? p.HitDie;
            var m = ReadMagic(magic) ?? p.Magic;
            ability.Watermark = p.CastingAbility.Length > 0 && m == p.Magic ? p.CastingAbility : "Если есть";
            note.Text = (d == 0 ? "Выберите кость хитов" : $"Кость к{d} · На 1-м уровне {d} + мод. Тел., далее 1к{d} (или {d / 2 + 1}) + мод. Тел.") +
                $" · {MagicLabels[(int)m]}" + (p.SubclassLevels.Length == 0 ? "" : $" · Уровни подкласса — {string.Join(", ", p.SubclassLevels)}");
            foreach (var update in refresh) update();
        }
        profile.SelectionChanged += (_, _) => Update();
        magic.SelectionChanged += (_, _) => Update();
        die.SelectionChanged += (_, _) => Update();
        Update();

        FinishOriginEditor(page, () =>
        {
            var item = new HomebrewClass
            {
                Id = draft.Id, AdditionalData = draft.AdditionalData, Name = OriginText(name), Source = OriginText(source),
                Profile = Profile().Name, HitDie = Die(), Magic = ReadMagic(magic), CastingAbility = OriginText(ability),
                Description = OriginText(description), Abilities = abilities(), Saves = saves(), Armor = OriginText(armor),
                Weapons = OriginText(weapons), Tools = OriginText(tools), Skills = OriginText(skills),
                Equipment = OriginText(equipment), Multiclass = OriginText(multiclass), Spellcasting = OriginText(casting),
                SubclassTitle = OriginText(title), Levels = readLevels(),
                Subclasses = readers.Select(read => read()).OfType<HomebrewSubclass>().ToList()
            };
            _library.SaveClass(item);
            return item.Id;
        }, finish ?? ShowClassCollection, existing?.Id);
    }
}
