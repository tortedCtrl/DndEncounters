using Avalonia;
using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private static Border ArtifactInset(Control content)
    {
        var card = CardWithContent(content);
        card.Margin = new Thickness(20,0,0,4);
        card.Padding = new Thickness(14);
        return card;
    }

    private Button ArtifactSpellLink(HomebrewSpell spell) =>
        ActionButton($"{spell.Name} · {SpellLevel(spell.Level)}", () =>
        {
            var (summary,details) = SpellContent(spell);
            ShowSpellWindow(spell.Name,new StackPanel { Spacing = 12, Children = { summary,details } });
        });

    private Action<HomebrewMagicItem> AddArtifactEditor(StackPanel page, HomebrewMagicItem? original, Action<string,bool> description, bool spellTable = false)
    {
        var section = spellTable ? Section("Таблицы результатов", "Выберите прямой результат или бросок. Эффекты таблицы применяются вручную.") : Section("Действия артефакта", "Каждое действие имеет свою таблицу. Расход и заклинания используют общий запас зарядов.");
        page.Children.Add(section);
        var body = (StackPanel)section.Child!;
        var lifetime = Input("Пусто для постоянных зарядов", text: original?.ChargeLifetimeSeconds > 0 ? original.ChargeLifetimeSeconds.ToString() : "");
        if (!spellTable) body.Children.Add(Field("Срок каждого заряда в секундах · временные заряды начинают с нуля",lifetime));
        var list = new StackPanel { Spacing = 12 };
        body.Children.Add(list);
        var readers = new List<Func<ArtifactPower>>();
        static int Number(TextBox field, int fallback = 0) =>
            string.IsNullOrWhiteSpace(field.Text) ? fallback : ParseInt(field.Text) ?? -1;

        void AddPower(ArtifactPower? saved)
        {
            var name = Input("Например, удар щитом или реакция",text:saved?.Name);
            var mode = Select(spellTable ? ArtifactRules.Modes.Take(2) : ArtifactRules.Modes,"Как определить результат");
            mode.SelectedIndex = (int)(saved?.Mode ?? ArtifactMode.Dice);
            var cost = Input("Без расхода",text:saved?.Cost > 0 ? saved.Cost.ToString() : "");
            var ability = Select(["Все", .. MonsterRules.AbilityNames],"Характеристика");
            ability.SelectedItem = saved?.Ability ?? "Все";
            var equipped = new CheckBox { Content = "Только в экипировке", IsChecked = saved?.Equipped ?? false };
            var repeat = new CheckBox { Content = "Повтор результата отключает действие", IsChecked = saved?.StopOnRepeat ?? false };
            var group = new StackPanel { Spacing = 10 };
            var card = CardWithContent(group);
            var outcomes = new List<Func<ArtifactRow>>();
            var table = new StackPanel { Spacing = 8 };
            var rows = new StackPanel { Spacing = 8 };
            var hint = EditorNote();
            table.Children.Add(hint);
            table.Children.Add(rows);
            void AddRow(ArtifactRow? row)
            {
                var through = Input("До", text: (row?.Through ?? (outcomes.LastOrDefault()?.Invoke().Through ?? 0)+1).ToString());
                var note = Input("Условие, область, СЛ, последствия",multiline:true,text:row?.Text);
                var recipient = Select(["На себя","Цель"],"На кого действует");
                recipient.SelectedIndex = row?.Target.Length > 0 ? 1 : 0;
                var target = Input("Например, атакующий или союзники в 30 фт.",text:row?.Target == "Цель" ? "" : row?.Target);
                target.IsVisible = recipient.SelectedIndex == 1;
                recipient.SelectionChanged += (_,_) => target.IsVisible = recipient.SelectedIndex == 1;
                string Target() => recipient.SelectedIndex != 1 ? "" : OriginText(target) is { Length: > 0 } text ? text : "Цель";
                var secondary = Input("Через запятую, например огонь, холод",text:row?.Secondary);
                var rounds = Input("1 или 1к4",text:row?.Rounds);
                var multiplier = Input("1",text:row?.Multiplier.ToString());
                var save = Select(["Без спасброска", .. MonsterRules.AbilityNames],"Спасбросок цели");
                save.SelectedIndex = Array.IndexOf(MonsterRules.AbilityNames,row?.Save) + 1;
                var dc = Input("СЛ",text:row?.Difficulty > 0 ? row.Difficulty.ToString() : "");
                var half = new CheckBox { Content = "Половина урона при успехе", IsChecked = row?.Half ?? false };
                var turn = Input("Например, 1к4",text:row?.OnTurn);
                var attack = Input("Например, 2к6",text:row?.OnAttack);
                var fields = new StackPanel { Spacing = 8 };
                fields.Children.Add(FieldRow("*,*",Field("На кого действует",recipient),Field("Раунды",rounds)));
                fields.Children.Add(target);
                var parameters = new StackPanel { Spacing = 6, IsVisible = target.IsVisible };
                fields.Children.Add(parameters);
                var targeting = TargetFields(parameters,row?.Targeting);
                recipient.SelectionChanged += (_,_) => parameters.IsVisible = recipient.SelectedIndex == 1;
                fields.Children.Add(Field("Описание результата",note));
                fields.Children.Add(FieldRow("2*,*",Field("Дополнительный бросок по списку",secondary),Field("Множитель значений",multiplier)));
                var extra = new StackPanel { Spacing=8 };
                extra.Children.Add(FieldRow("*,100",Field("Спасбросок цели",save),Field("СЛ",dc)));
                extra.Children.Add(half);
                extra.Children.Add(FieldRow("*,*",Field("В начале хода",turn),Field("При атаке",attack)));
                fields.Children.Add(Collapsible("Спасбросок и повторные броски",ArtifactInset(extra),false));
                var spell = row?.Spell;
                var selection = new StackPanel { Spacing = 6 };
                var picker = new StackPanel { Spacing = 8 };
                var listCard = ArtifactInset(picker);
                listCard.IsVisible = false;
                if (!spellTable) fields.Children.Add(selection);
                fields.Children.Add(listCard);
                void Choose(HomebrewSpell? value)
                {
                    spell = value;
                    listCard.IsVisible = false;
                    selection.Children.Clear();
                    if (spell != null)
                        selection.Children.Add(HeroRow(ArtifactSpellLink(spell),ActionButton("Убрать заклинание",()=>Choose(null))));
                    selection.Children.Add(ActionButton(spell == null ? "+ Заклинание" : "Заменить заклинание",TogglePicker));
                    UpdateSummary();
                }
                void TogglePicker()
                {
                    listCard.IsVisible = !listCard.IsVisible;
                    if (!listCard.IsVisible || picker.Children.Count > 0) return;
                    picker.Children.Add(ActionButton("Закрыть список",TogglePicker));
                    var spells = _library.AllSpells.Append(ArtifactExamples.Agathys).DistinctBy(x=>x.Id);
                    AddCollection(picker,SpellFields(spells),new(),(entry,_) =>
                        ActionButton($"{entry.Name} · {SpellLevel(entry.Level)} · {entry.School}" +
                            (entry.Id == ArtifactExamples.Agathys.Id ? " · Статуэтка" : ""),()=>Choose(entry)),
                        ()=>Card("Заклинания не найдены","Измените запрос или фильтры."),maxListHeight:280);
                }
                var effects = AddEffectEditor(fields,row == null ? null : new(true,row.Effects),EffectScope.Outcome,(_,_)=>{});
                ArtifactRow Read() => new(Number(through),OriginText(note),effects()?.Effects ?? [],Target(),
                    OriginText(secondary),OriginText(rounds),Number(multiplier,1),
                    save.SelectedIndex>0 ? (string)save.SelectedItem! : "",Number(dc),half.IsChecked==true,
                    OriginText(turn),OriginText(attack),spell) { Targeting = parameters.IsVisible ? targeting() : null };
                outcomes.Add(Read);
                var container = new StackPanel { Spacing = 5 };
                var summary = new TextBlock { TextWrapping=Avalonia.Media.TextWrapping.Wrap, VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center };
                void UpdateSummary()
                {
                    var caption = OriginText(note) is { Length: > 0 } text ? text.Split('\n')[0] : spell?.Name ?? "Настроить результат";
                    summary.Text = caption.Length > 38 ? caption[..35] + "…" : caption;
                }
                Choose(spell);
                note.TextChanging += (_,_) => UpdateSummary();
                container.Children.Add(FieldRow("100,*,Auto",Field("До включ.",through),summary,
                    Trash("Удалить результат",()=> { outcomes.Remove(Read); rows.Children.Remove(container); })));
                container.Children.Add(Collapsible("Параметры результата",ArtifactInset(fields),row == null));
                rows.Children.Add(container);
            }
            table.Children.Add(ActionButton("+ Результат",()=>AddRow(null)));
            var id = saved?.Id ?? Guid.NewGuid();
            ArtifactMode Mode() => (ArtifactMode)mode.SelectedIndex;
            ArtifactPower ReadPower() => new(OriginText(name),Mode(),table.IsVisible ? outcomes.Select(read=>read()).ToList() : [])
            {
                Id=id, Equipped=equipped.IsChecked == true, Cost=cost.IsEnabled ? Number(cost) : 0,
                Ability=ability.SelectedItem as string ?? "Все", StopOnRepeat=repeat.IsVisible && repeat.IsChecked == true
            };
            group.Children.Add(FieldRow("*,Auto",Field("Название действия",name,true),Trash("Удалить действие",()=>
            {
                list.Children.Remove(card);
                readers.Remove(ReadPower);
                description("Действия",readers.Count>0);
            })));
            if (spellTable) group.Children.Add(Field("Результат",mode));
            else group.Children.Add(FieldRow("2*,*",Field("Результат",mode),Field("Расход зарядов",cost)));
            if (!spellTable) group.Children.Add(HeroRow(equipped,repeat));
            group.Children.Add(ability);
            group.Children.Add(table);
            void Toggle()
            {
                var kind=Mode();
                ability.IsVisible=kind is ArtifactMode.LegendaryCheck or ArtifactMode.LegendarySave;
                table.IsVisible=!ability.IsVisible;
                cost.IsEnabled=kind!=ArtifactMode.Charges;
                repeat.IsVisible=kind == ArtifactMode.Dice;
                hint.Text=kind switch
                {
                    ArtifactMode.Direct => "Один результат с границей 1.",
                    ArtifactMode.Charges => "Последняя граница равна максимуму зарядов. При активации тратятся все накопленные заряды.",
                    _ => "Последняя граница задаёт кость. Например, 2, 5 и 6 означают диапазоны 1–2, 3–5 и 6 на к6."
                };
                if (table.IsVisible && outcomes.Count==0) AddRow(null);
            }
            if (saved != null) foreach (var row in saved.Rows) AddRow(row);
            mode.SelectionChanged+=(_,_)=>Toggle();
            Toggle();
            list.Children.Add(card);
            readers.Add(ReadPower);
            description("Действия",true);
        }
        foreach (var power in original?.Powers ?? []) AddPower(power);
        body.Children.Add(ActionButton(spellTable ? "+ Таблица" : "+ Действие артефакта",()=>AddPower(null)));
        return item =>
        {
            item.ChargeLifetimeSeconds=Number(lifetime);
            item.Powers=readers.Select(read=>read()).ToList();
        };
    }
}
