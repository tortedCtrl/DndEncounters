using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Controls;
using static DndEncounters.SelfParameter;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void AddItemSpells(StackPanel panel, Gear g)
        {
            var item = g.Item;
            if (item.Spells.Count == 0) return;
            string? blocked = !Equipment2014.CanUse(S,item) ? "Требуется владение" :
                item.RequiresAttunement && !g.Attuned ? "Требуется настройка" :
                !MagicItems2014.CanCast(g) ? "Экипируйте предмет" : null;
            if (blocked != null) panel.Children.Add(Text(blocked));
            if (g.SpentItemSpells.Count > 0)
                panel.Children.Add(Button("Наступил рассвет · восстановить заклинания", () => Commit(g.SpentItemSpells.Clear)));
            if (MagicItems2014.IsRing(g))
                panel.Children.Add(Text(g.RingPlane == null ? "Выберите стихию в снаряжении" :
                    $"Стихия · {g.RingPlane}. Подчинение чудовища действует только на соответствующего элементаля."));
            foreach (var entry in item.Spells.Where(e => MagicItems2014.Granted(g,e)))
            {
                var spell = MagicItems2014.Spell(g,entry);
                var effect = spell?.ForCaster(S,entry.Rank ?? spell.Level,Auto.Effects,fixedDc:g.Magic?.ItemDc);
                panel.Children.Add(w.SpellLink(entry.Spell,""));
                if (effect != null) panel.Children.Add(Text(effect.Preview()));
                if (entry.NoConcentration) panel.Children.Add(Text("Без концентрации"));
                if (entry.RequiresSpell > 0 && SpellBook2014.ByNumber.TryGetValue(entry.RequiresSpell,out var required))
                    panel.Children.Add(Text($"Требуется активное заклинание «{required.Name}»"));
                var cost = entry.OncePerDawn ? (!Auto.ItemCharges ? "расход вручную" :
                    g.SpentItemSpells.Contains(entry.Spell.Id) ? "до рассвета" : "раз до рассвета") : entry.Cost == 0 ? "без зарядов" : Auto.ItemCharges ? $"−{entry.Cost} зар." : "заряды вручную";
                panel.Children.Add(Button($"Применить · {entry.Spell.Name} · {cost}", () =>
                    Commit(() => HeroRules2014.UseItemSpell(S, g, entry, Auto), effect?.Roll is { } r ? $"{r.Label()} = {r.Roll().Total}" : entry.Spell.Name),
                    true, blocked == null && spell != null && MagicItems2014.Ready(S,g,entry,Auto.ItemCharges)));
            }
        }

        private void Spells()
        {
            var sources = S.Gear.Where(g => g.Magic?.Spells.Count > 0 || MagicItems2014.DirectPowers(g).Any()).ToArray();
            if (sources.Length > 0)
            {
                var list = new StackPanel { Spacing = 10 };
                foreach (var gear in sources)
                {
                    list.Children.Add(Text(gear.Item.Name,18,true));
                    if (gear.Item.MaxCharges is int max)
                        list.Children.Add(Text($"Заряды {max-gear.Used}/{max}   {gear.Item.Recharge}"));
                    AddItemSpells(list,gear);
                    foreach (var power in MagicItems2014.DirectPowers(gear))
                    {
                        list.Children.Add(w.ArtifactSpellLink(power.Rows[0].Spell!));
                        list.Children.Add(PowerButton(gear,power));
                    }
                }
                body.Children.Add(Box("Заклинания от артефактов",list));
            }
            if (!S.Classes.Any(SpellRules2014.CanCast) &&
                S.Spells.Count == 0 && !OriginRules2014.Magic(S).Any())
            {
                if (sources.Length > 0) return;
                body.Children.Add(Box("✧  Магия",Text("Ваш класс пока не позволяет накладывать заклинания.",19,true),
                    Text("Когда герой освоит магию, здесь появятся его заклинания и доступные ячейки.")));
                return;
            }
            if (editor == null) body.Children.Add(Button("Выбрать или создать заклинание", () => EditHere(8)));
            foreach (var (key, spell, shortRest) in OriginRules2014.Magic(S))
            {
                bool used = S.Used.GetValueOrDefault(key) > 0;
                body.Children.Add(Box(key, spell.Unlimited ? Text("Без расхода ячеек") :
                    HeroRow(Text(shortRest ? "Раз за короткий или длительный отдых" : "Раз за длительный отдых"),
                        Button(used ? "Вернуть применение" : Auto.FeatUses ? "Применить без ячейки" : "Отметить расход вручную",
                            () => Commit(() => S.Used[key] = used ? 0 : 1)))));
            }
            if (S.Classes.All(c => c.Magic == ClassMagic.None) && (S.Get("Атака заклинанием").Length > 0 || S.Get("СЛ заклинаний").Length > 0))
                body.Children.Add(Box("Магия", HeroRow(Roll("Атака", stats.Value(SpellAttack, 0)), Text($"СЛ {stats.Value(SpellSaveDc, 0)}"))));
            foreach (var c in S.Classes.Where(c => c.Magic != ClassMagic.None))
            {
                var bonus = stats.Mastery + stats.Mod(c.Casting);
                body.Children.Add(Box($"{c.Name} · {Training2014.Short(c.Casting)}", Text(SpellRules2014.Summary(S,c,stats)),
                    HeroRow(Roll("Атака", stats.Value(SpellAttack, bonus)), Text($"СЛ {stats.Value(SpellSaveDc, 8 + bonus)}", 18))));
            }
            foreach (var c in S.Classes)
                foreach (var name in SpellRules2014.Granted(S,c).Where(n => !S.Spells.Any(sp =>
                    sp.Name.Split('[')[0].Trim().Equals(n, StringComparison.OrdinalIgnoreCase))))
                    body.Children.Add(Text($"✦ {name} · {c.Subclass} · всегда доступно, полной карточки нет"));
            if (ClassAbilities2014.Level(S,"Лунное чародейство") is > 0 and var lunar)
            {
                var phase = Metamagic2014.Phase(S);
                body.Children.Add(Box("Лунное воплощение · "+phase,lunar < 6 ? Text("Выберите фазу после длительного отдыха.") :
                    HeroRow(Metamagic2014.Phases.Where(p => p != phase).Select(p => Button(p+" · −1 ед.",
                        () => Commit(() => Metamagic2014.ChangePhase(S,p,Auto.FeatUses)))).ToArray())));
            }
            if (Auto.WildMagic && ClassAbilities2014.Level(S,"Дикая магия") > 0)
                body.Children.Add(Text($"Дикая магия · волна при к20 ≤ {WildMagic2014.Threshold(S,Auto)}",16,true));
            var sorcerer = SpellRules2014.Sorcerer(S);
            if (sorcerer >= 2)
            {
                int points = sorcerer - S.Used.GetValueOrDefault(SpellRules2014.Points);
                body.Children.Add(Box($"Гибкое заклинательство · {points}/{sorcerer} единиц",
                    Text("Бонусное действие · созданные ячейки исчезнут после длительного отдыха."),
                    HeroRow(SpellRules2014.Costs.Select((cost,i) => Button($"+ ячейка {i+1} · −{cost} ед.",
                        () => Commit(() => SpellRules2014.Convert(S,i+1,true)), enabled:points >= cost)).ToArray())));
            }
            foreach (bool pact in new[] { false, true })
            {
                var slots = HeroRules2014.Slots(S, pact);
                var used = pact ? S.UsedPact : S.UsedSlots;
                if (slots.All(n => n == 0)) continue;
                var panel = Stack();
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] <= 0) continue;
                    int index = i;
                    var row = HeroRow(Text($"{i+1} круг    {Math.Max(0, slots[i] - used[i])} / {slots[i]}"),
                        Button("Потратить", () => Commit(() => used[index]++), enabled: used[i] < slots[i]),
                        Button("Вернуть", () => Commit(() => used[index]--), enabled: used[i] > 0));
                    if (sorcerer >= 2)
                    {
                        int points = Math.Min(index+1, S.Used.GetValueOrDefault(SpellRules2014.Points));
                        row.Children.Add(Button($"Обменять · +{points} ед.", () => Commit(() => SpellRules2014.Convert(S,index+1,false,pact)),
                            enabled:points > 0 && used[i] < slots[i]));
                    }
                    panel.Children.Add(row);
                }
                body.Children.Add(Box(pact ? "Магия договора" : "Ячейки заклинаний", panel));
            }
            if (S.Get("Прочие заклинания и ритуалы").Length > 0) body.Children.Add(Box("Прочие заклинания", SheetDescription(S.Get("Прочие заклинания и ритуалы"))));
            var spells = SpellFields(S.Spells);
            spells.Flag("Подготовка", "Подготовлено", "Не подготовлено", x => SpellRules2014.Ready(S,x));
            w.AddCollection(body, spells, filters.Sort, (spell, _) => SpellBox(spell), () => Text("Нет выбранных заклинаний."), selection: filters,
                groupLevel: spell => filters.Sort.Index == 1 ? spell.Level : null, groupHeading: level => Text(level == 0 ? "Заговоры" : $"{level} круг",21,true));
        }

        private Control SpellBox(HomebrewSpell spell)
        {
            var options = SpellScaling.Available(S, spell, Auto.SpellSlots).ToList();
            var freePool = SpellRules2014.FreeCast(S,spell);
            int freeLeft = freePool == null ? 0 : (freePool == "Звёздная карта" ? stats.Mastery : 1)-S.Used.GetValueOrDefault(freePool);
            bool free = freePool != null && (!Auto.FeatUses || freeLeft>0);
            if (free) options.Insert(0,(false,spell.Level,freeLeft));
            var available = SpellRules2014.Ready(S,spell);
            var owner = SpellRules2014.Owner(S,spell);
            var panel = Stack(w.SpellLink(spell), Text($"{spell.CastingTime}   ·   {spell.Range}   ·   {spell.Duration}" +
                (spell.Concentration ? "   ·   Концентрация" : "")));
            if (SpellRules2014.Automatic(S, spell)) panel.Children.Add(Text("✦ Доступно от подкласса"));
            else if (!available) panel.Children.Add(Text("Не подготовлено · измените подготовку при длительном отдыхе."));
            else if (options.Count == 0) panel.Children.Add(Text("Нет подходящих ячеек."));
            if (available)
            {
                if (Auto.Effects && spell.Concentration && S.Concentrating) panel.Children.Add(Text("Новое заклинание заменит текущую концентрацию.", 14, true));
                bool support = SpellBook2014.SupportsAlly(spell);
                var other = new CheckBox { Content = support ? "Применить к союзнику" : "Лечить союзника · результат для другой цели",
                    IsChecked = support ? spell.BookId is 24 or 33 or 125 or 208 or 94 : spell.Target != SelfCast.TargetName };
                var zero = new CheckBox { Content = "У цели 0 хитов" };
                bool healing = spell.Roll?.Kind == SpellRollKind.Healing && spell.Target != SelfCast.TargetName;
                var allies = (support || healing) && Auto.Effects ? w.SheetHeroes.Where(h => h.Id != hero.Id &&
                    h.Sheet?.Edition == 2014 && Life2014.Dead(h.Sheet) == (spell.BookId is 24 or 33 or 125 or 208)).ToArray() : [];
                var target = w.Select(allies.Select((h,i) => $"{i+1}. {h.Name} · {h.Sheet!.Current}/{h.MaxHitPoints} хитов")
                    .Prepend("Только показать результат"),"Применить к листу союзника");
                w.UseTargetPictures(target,allies,1);
                target.SelectedIndex = 0;
                Hero? Recipient() => other.IsChecked == true && target.SelectedIndex > 0 ? allies[target.SelectedIndex-1] : null;
                bool AtZero() => Recipient() is {} ally ? ally.Sheet!.Current == 0 : zero.IsChecked == true;
                ComboBox? condition = null;
                if (SpellBook2014.Options(spell) is { Length: > 0 } choices)
                {
                    if (spell.BookId == 3938) choices = choices.Where(x => !new HeroStats(S).Trained(x)).ToArray();
                    condition = w.Select(choices, "Выберите вариант");
                    if (choices.Length > 0) condition.SelectedIndex = 0;
                    panel.Children.Add(w.Field(spell.BookId switch
                    {
                        3052 => "Источник силы", 3938 => "Навык", 155 => "Что устранить", 457 => "Состояние цели", _ => "Сопротивление урону"
                    },condition));
                }
                int limit = SpellBook2014.GroupLimit(spell);
                bool group = limit > 0 && allies.Length > 0 && editor == null;
                var selectedHeroes = new HashSet<Guid>();
                if (group)
                {
                    var count = Text($"Выберите до {limit} целей · без выбора только результат");
                    panel.Children.Add(count);
                    w.AddCollection(panel, HeroFields(allies.Prepend(hero).ToList()),new(), (h,_) =>
                    {
                        var check = new CheckBox { Content = $"{h.Name}{(h.Id == hero.Id ? " (вы)" : "")} · {h.Sheet!.Current}/{h.MaxHitPoints} хитов",
                            IsChecked = selectedHeroes.Contains(h.Id) };
                        if (w._sheetBattle?.ActiveCombat.Heroes.Find(m => m.HeroId == h.Id) is {} member)
                            check.Content = w.TargetLabel(member);
                        check.IsCheckedChanged += (_,_) =>
                        {
                            if (check.IsChecked == true) selectedHeroes.Add(h.Id);
                            else selectedHeroes.Remove(h.Id);
                            count.Text = $"Выбрано целей · {selectedHeroes.Count} из {limit}";
                        };
                        return check;
                    }, () => Text("Герои не найдены"),maxListHeight:210);
                    other.IsChecked = true;
                }
                else if (healing || support)
                {
                    target.IsEnabled = other.IsChecked == true;
                    panel.Children.Add(other);
                    if (allies.Length > 0) panel.Children.Add(w.Field("Применить к листу союзника",target));
                    if (ClassAbilities2014.Level(S,"Домен упокоения") > 0) panel.Children.Add(zero);
                    other.IsCheckedChanged += (_,_) => target.IsEnabled = other.IsChecked == true;
                    target.SelectionChanged += (_,_) => zero.IsVisible = target.SelectedIndex <= 0;
                }
                var meta = Metamagic2014.Choices(S).Where(m => Metamagic2014.Fits(m.Name,spell)).ToList();
                var selection = w.Select(meta.Select(m => m.Name).Prepend("Без метамагии"),"Метамагия");
                selection.SelectedIndex = 0;
                var elements = w.Select(DamageTypes.All.Where(d => Metamagic2014.Elements.Contains(d.Type) && d.Type != spell.Roll?.DamageType).Select(d => d.Name),"Заменить тип урона");
                elements.IsVisible = false;
                string Choice() => selection.SelectedIndex > 0 ? meta[selection.SelectedIndex-1].Name : "";
                if (meta.Count > 0)
                {
                    var help = Stack();
                    selection.SelectionChanged += (_,_) =>
                    {
                        help.Children.Clear();
                        elements.IsVisible = Choice() == "Преобразованное заклинание";
                        if (selection.SelectedIndex > 0)
                        {
                            help.Children.Add(w.CreateFormattedTextBlock(meta[selection.SelectedIndex-1].Text));
                            help.Children.Add(Text("Расход · " + (Choice() == "Удвоенное заклинание" ? "по кругу ячейки, минимум 1" :
                                Metamagic2014.Cost(Choice(),spell.Level).ToString()) + " ед. чародейства"));
                        }
                    };
                    panel.Children.Add(Stack(selection,help,elements));
                }
                var discount = new CheckBox { Content = "Лунные дары · уменьшить стоимость метамагии на 1",IsVisible=false };
                if (Metamagic2014.Matches(S,spell) && (!Auto.FeatUses || S.Used.GetValueOrDefault(Metamagic2014.Boons)<stats.Mastery))
                {
                    panel.Children.Add(discount);
                    selection.SelectionChanged += (_,_) => discount.IsVisible = Choice().Length>0;
                }
                foreach (var (o,index) in options.Select((item,index)=>(item,index)))
                {
                    bool withoutSlot = free && index == 0;
                    DamageType? Element() => Choice() == "Преобразованное заклинание" ? DamageTypes.Parse(elements.SelectedItem as string) : null;
                    SpellResult Preview() => spell.ForCaster(S,o.Rank,Auto.Effects,other.IsChecked == true,AtZero(),Element()).Choose(spell,condition?.SelectedItem as string);
                    var effect = Preview();
                    var preview = Text(effect.Preview());
                    void Update() => preview.Text = Preview().Preview();
                    other.IsCheckedChanged += (_,_) => Update();
                    zero.IsCheckedChanged += (_,_) => Update();
                    target.SelectionChanged += (_,_) => Update();
                    selection.SelectionChanged += (_,_) => Update();
                    elements.SelectionChanged += (_,_) => Update();
                    if (condition != null) condition.SelectionChanged += (_,_) => Update();
                    var action = Button(withoutSlot ? $"{freePool} · {freeLeft}" : o.Rank == 0 ? "Заговор" : $"{(o.Pact ? "Договор" : "Ячейка")} {o.Rank} · {o.Remaining}", () =>
                    {
                        var recipients = group
                            ? allies.Where(h => selectedHeroes.Contains(h.Id)).Select(h => h.CopyForEditing()).ToArray()
                            : Recipient() is {} one ? [one.CopyForEditing()] : Array.Empty<Hero>();
                        var members = recipients.Select(h=>h.Sheet!).ToList();
                        if (selectedHeroes.Contains(hero.Id)) members.Add(S);
                        var ally = group ? null : recipients.FirstOrDefault();
                        Commit(() =>
                        {
                            QueueSpellConditions(spell);
                            effect = SpellScaling.Cast(S,spell,o.Rank,o.Pact,Auto,other.IsChecked == true,AtZero(),Choice(),Element(),withoutSlot,discount.IsChecked == true, ally?.Sheet, condition?.SelectedItem as string,
                                group && members.Count > 0 ? members : null);
                            if (ally?.Sheet is {} sheet && effect.RolledHealing is {} amount)
                                new HeroStats(sheet).ChangeHealth((int)Math.Clamp(amount,0,int.MaxValue),false);
                        },report: () => spell.Name + (Choice().Length > 0 ? " · " + Choice() : "") + (Auto.Effects ? "" : " · Эффекты вручную") +
                            (o.Rank > 0 && !Auto.SpellSlots ? " · Ячейка не списана" : "") +
                            (effect.Roll == null ? "" : $" · {effect.Roll.Label()} = {effect.RolledHealing ?? effect.Roll.Roll().Total}") +
                            SpellBook2014.Report(spell, o.Rank) +
                            string.Concat(recipients.Select(h => $" · {h.Name} · {h.Sheet!.Current}/{h.MaxHitPoints} хитов")) +
                            (selectedHeroes.Contains(hero.Id) ? $" · Вы · {S.Current}/{hero.MaxHitPoints} хитов" : ""),recipients:recipients);
                    },true);
#if MOBILE
                    panel.Children.Add(action);
                    panel.Children.Add(w.Collapsible("Подробности", preview, false));
#else
                    panel.Children.Add(FieldRow("160,*", action, preview));
#endif
                }
            }
            if (spell.Ritual && owner != null && (SpellRules2014.Book(owner) || available && owner.Name is "Бард" or "Жрец" or "Друид" or "Изобретатель"))
                panel.Children.Add(Button("Ритуал без ячейки", () =>
                {
                    if (Auto.Effects) Commit(() => { QueueSpellConditions(spell); SpellBook2014.Apply(S, spell, spell.ForCaster(S,spell.Level)); });
                    else Notice(spell.Name + " · Ритуал без ячейки · примените эффект вручную");
                }));
            return Box($"{SpellLevel(spell.Level)}   ·   {owner?.Name ?? spell.Classes}", panel);
        }

        private void Equipment()
        {
            body.Children.Add(Button("Добавить снаряжение", () =>
            {
                var panel = Stack();
                var picker = new Wizard(w,hero,true);
                picker.GearPicker(panel, item =>
                {
                    CloseDialog(panel);
                    Commit(() => picker.AddGear(item), $"Добавлено · {item.Name}");
                });
                w.ShowSpellWindow("Добавить снаряжение",panel,modal:true);
            },true));
            if (Loadout2014.Unarmed(S) is {} unarmed)
                body.Children.Add(Button($"Безоружный удар · {Training2014.Short(unarmed.Ability)} {FormatModifier(unarmed.Bonus)} · {unarmed.Damage!.Label()}",
                    () => D20("Безоружный удар",unarmed.Bonus,attack:unarmed),true));
            var coins = Coins.Select(k => editor?.Value(k,"0") ?? w.Input(k, S.Get(k))).ToArray();
            var wallet = FieldRow("*,*,*,*,*", coins.Select((c, i) => Stack(Text(Coins[i]), c)).ToArray());
            if (editor != null) body.Children.Add(Box("Кошель",wallet));
            else body.Children.Add(Box("Кошель",wallet,
                Button("Обновить кошель", () => Commit(() =>
                {
                    for (int i = 0; i < coins.Length; i++) S.Fields[Coins[i]] = coins[i].Text ?? "";
                }))));
            var large = S.Gear.Where(Loadout2014.Large).ToList();
            var pack = S.Gear.Except(large).ToList();
            var hint = Text("Нажмите на карточку снаряжения, чтобы прочитать описание");
            hint.VerticalAlignment = VerticalAlignment.Center;
            if (large.Count > 0)
            {
                var fields = new CollectionFields<Gear>(large, g => g.Item.Name);
                fields.ManualOrder(large.IndexOf);
                fields.Text("Тип", g => g.Item.Category, sort: "По типу", search: true);
                fields.Flag("Экипировка", "Используется", "В рюкзаке", Loadout2014.Equipped);
                w.AddCollection(body, fields, filters.Sort, (g, _) => GearBox(g), () => Text("Ничего не найдено."), selection: filters, filterHint: hint);
            }
            var list = Stack();
            if (pack.Count > 0)
            {
                var fields = new CollectionFields<Gear>(pack,g => g.Item.Name);
                fields.Text("Тип",g => g.Item.Category,sort:"По типу",search:true);
                fields.Number("Количество",g => g.Quantity,"По количеству");
                w.AddCollection(list,fields,packFilters.Sort,(g,_) =>
                    FieldRow("*,Auto",w.Collapsible($"{g.Item.Name}  × {g.Quantity}",GearBox(g),false),DeleteGear(g)),
                    () => Text("Ничего не найдено."),selection:packFilters,filterHint:large.Count == 0 ? hint : null);
            }
            if (S.Background is {} origin)
                foreach (var line in Equipment2014.BackgroundItems(origin))
                    if (!S.Gear.Any(g => g.OriginChoice == $"Снаряжение/{origin.Id}/{line}")) list.Children.Add(Text("• " + line));
            if (S.Get("Прочее снаряжение").Length > 0) list.Children.Add(SheetDescription(S.Get("Прочее снаряжение")));
            body.Children.Add(Box("Рюкзак",list));
        }

        private CollectionSelection packFilters = new();
        private Button DeleteGear(Gear g) => w.Trash(() => Commit(() =>
        {
            ArtifactRules.RemoveGear(S,g);
            if (g.OriginChoice != null) S.Fields.Remove(g.OriginChoice);
        }));

        private static string WeaponDamage(SpellRoll? roll)
        {
            if (roll == null) return "Урон не указан";
            var type = roll.DamageType is {} damage ? " " + DamageTypes.All.First(d=>d.Type==damage).Name.ToLowerInvariant() : "";
            return "Урон " + SelfEffects.AmountText(roll.Amount).Replace(" ","") + type;
        }

        private Control GearBox(Gear g)
        {
            var item = g.Item;
            bool available = !item.RequiresAttunement || g.Attuned;
            StackPanel Description() => Stack(SheetDescription($"{item.Category} · {item.Weight} · {item.Price}  {item.Activation}  {item.AttunementCondition}"),
                SheetDescription(Equipment2014.Description(item)));
            var primary = Loadout2014.Large(g);
            bool compact = primary && g.Equipment != null;
            var panel = compact ? Stack() : Description();
            var properties = new List<string>();
            Control? arrows = null;
            if (primary)
            {
                var large = S.Gear.Where(Loadout2014.Large).ToList();
                int index = large.IndexOf(g);
                void Move(int d) => Commit(() =>
                {
                    int i = S.Gear.IndexOf(g), j = S.Gear.IndexOf(large[index+d]);
                    (S.Gear[i],S.Gear[j]) = (S.Gear[j],S.Gear[i]);
                    filters.Sort.Index = 0;
                    filters.Sort.Reverse = false;
                });
                arrows = HeroRow(Button("↑", () => Move(-1),enabled:index > 0),
                    Button("↓", () => Move(1),enabled:index+1 < large.Count));
            }
            if (g.Equipment is { } e)
            {
                var propertyText = $"{e.Properties}   {e.Range}   {e.Capacity}   {e.ArmorClass}";
                if (compact) properties.Add(propertyText);
                else panel.Children.Add(SheetDescription(propertyText));
                if (Equipment2014.Requirement(e) is { Length: > 0 } need)
                {
                    int rank = Equipment2014.Rank(S, e);
                    string level = rank switch { 2 => "Компетентность", 1 => "Владение", _ => "Нет владения" };
                    if (compact) properties.Add($"{level} · {need}");
                    else panel.Children.Insert(0, Text($"{level} · {need}", 16, true));
                    if (rank == 0 && !compact)
                    {
                        panel.Children.Insert(1, Text($"Только хранение · × {g.Quantity}. Укажите владение в редакторе листа в разделе «Владения»."));
                        if (g.Held || g.Worn || g.Attuned)
                            panel.Children.Add(Button("Убрать в рюкзак", () => Commit(() => g.Held = g.Worn = g.Attuned = false)));
                        return Box(e.Name, panel);
                    }
                    if (Equipment2014.Tool(e))
                    {
                        var controls = Stack(Text($"Проверка · к20 + характеристика + {rank * stats.Mastery} за {level.ToLowerInvariant()}"));
                        var toolDc = Auto.CheckResults && !Auto.AutomaticSuccess ? w.Input("СЛ · можно оставить пустой") : null;
                        if (e.ToolActions.Length > 0 && toolDc != null)
                        {
                            var action = w.Select(e.ToolActions.Select(x => $"{x.Name} · СЛ {x.Difficulty?.ToString() ?? "по решению мастера"}"), "Выберите действие для подстановки СЛ");
                            action.SelectionChanged += (_, _) =>
                            {
                                if (action.SelectedIndex >= 0) toolDc.Text = e.ToolActions[action.SelectedIndex].Difficulty?.ToString() ?? "";
                            };
                            controls.Children.Add(action);
                        }
                        if (toolDc != null) controls.Children.Add(toolDc);
                        controls.Children.Add(HeroRow(MonsterRules.AbilityNames.Select(a =>
                            Roll(Training2014.Short(a), Equipment2014.ToolBonus(S, stats, e, a), check: true, toolDc: toolDc, ability:a)).ToArray()));
                        panel.Children.Insert(1, controls);
                    }
                }
            }
            if (compact)
            {

                if (g.Equipment!.ArmorClass.Length>0) panel.Children.Add(Text("КД " + g.Equipment.ArmorClass,17,true));
            }
            var actions = HeroRow(w.GearControls(S,g,a => Commit(a),compact),
                Button("−", () => Commit(() => g.Quantity--), enabled: g.Quantity > (g.Paired ? 2 : 1)),
                Text($"× {g.Quantity}"),Button("+", () => Commit(() => g.Quantity++), enabled: g.Quantity < int.MaxValue));
            if (!primary) panel.Children.Add(actions);
            if (item.RequiresAttunement) panel.Children.Add(Button(g.Attuned ? "Снять настройку" : "Настроиться",
                () => Commit(() => g.Attuned = !g.Attuned), g.Attuned, HeroRules2014.CanAttune(S, g)));
            if (g.Equipment?.Category == "Расходный материал")
                panel.Children.Add(Button(Auto.ItemCharges ? "Использовать · −1" : "Использовать · расход вручную", () =>
                {
                    string report = "";
                    Commit(() => report = Equipment2014.Consume(S, g, Auto), report: () => report);
                }, true, available));
            var attackSlot = new Border { Width = 60, VerticalAlignment = VerticalAlignment.Center };
            if (Loadout2014.Weapon(g))
            {
                var strike = g.Held && available ? Loadout2014.Attack(S,g) : null;
                var modifiers = HeroRow();
                modifiers.IsEnabled = strike != null;
                var power = new CheckBox { Content = "−5 к атаке, +10 к урону" };
                if (stats.PowerAttack(item)) modifiers.Children.Add(power);
                var thrown = new CheckBox { Content = "Метнуть оружие" };
                if (Loadout2014.Throwable(g) && Loadout2014.Category(g).Contains("рукопашное")) modifiers.Children.Add(thrown);
                var preview = Text(WeaponDamage(strike?.Damage ?? item.Roll ?? Loadout2014.Base(g)?.Roll),17,true);
                var left = new CheckBox { Content = "Атака левой рукой" };
                if (g.Paired) modifiers.Children.Add(left);
                Loadout2014.Strike Selected() => Loadout2014.Attack(S,g,power.IsChecked == true,thrown.IsChecked == true,left.IsChecked == true);
                void Update()
                {
                    var current = Selected();
                    preview.Text = WeaponDamage(current.Damage);
                }
                power.IsCheckedChanged += (_,_) => Update();
                left.IsCheckedChanged += (_,_) => Update();
                thrown.IsCheckedChanged += (_,_) => Update();
                var bonuses = Loadout2014.OnHit(S,g).Select(extra => (Extra:extra,Toggle:new CheckBox
                {
                    Content = $"{extra.Name} · +{extra.Count}к{extra.Sides} · {extra.Type} (раз в ход)"
                })).ToList();
                foreach (var bonus in bonuses) modifiers.Children.Add(bonus.Toggle);
                if (modifiers.Children.Count>0) panel.Children.Add(modifiers);
                panel.Children.Insert(0,preview);
                var sword = Button("", () =>
                {
                    var attack = Selected() with { Additional = bonuses.Where(b => b.Toggle.IsChecked == true).Select(b => b.Extra).ToArray() };
                    foreach (var bonus in bonuses) bonus.Toggle.IsChecked = false;
                    var hand = g.Paired ? (left.IsChecked == true ? " · левая рука" : " · правая рука") : "";
                    D20($"Атака · {item.Name}{hand}",attack.Bonus,attack:attack);
                },true);
                sword.Width = sword.Height = 60;
                sword.VerticalContentAlignment = VerticalAlignment.Center;
                sword.Content = new Avalonia.Controls.Shapes.Path
                {
                    Data = Avalonia.Media.Geometry.Parse("M 44,2 L 41,14 L 19,34 L 25,40 L 21,44 L 15,38 L 8,45 L 3,40 L 10,33 L 4,27 L 8,23 L 14,29 L 34,6 Z"),
                    Fill = Red, Width = 31, Height = 33, Stretch = Avalonia.Media.Stretch.Uniform
                };
                if (strike != null)
                {
                    ToolTip.SetTip(sword,$"Бросить атаку и урон · {Training2014.Short(strike.Ability)} {FormatModifier(strike.Bonus)}");
                    attackSlot.Child = sword;
                }
            }
            if (item.MaxCharges != null || FeatAction.IsKit(g))
            {
                int max = FeatAction.KitMax(g);
                panel.Children.Add(HeroRow(Text($"Заряды {max-g.Used}/{max}   {item.Recharge}"),
                    Button("− заряд", () => Commit(() =>
                    {
                        if (item.MaxCharges == null) g.Used++;
                        else ArtifactRules.Spend(g,1);
                    }), enabled: g.Used < max),
                    Button("+ заряд", () => Commit(() => ArtifactRules.Gain(g)), enabled: g.Used > 0)));
            }
            if (g.Magic is {} magic)
            {
                AddArtifactActions(panel,g,magic);
                if (MagicItems2014.IsRing(g))
                {
                    var plane = w.Select(MagicItems2014.Planes,"Выберите стихию");
                    plane.SelectedItem = g.RingPlane;
                    plane.SelectionChanged += (_,_) =>
                    {
                        if (plane.SelectedItem is string value && value != g.RingPlane)
                            Commit(() => { g.RingPlane = value; g.RingUnlocked = false; });
                    };
                    panel.Children.Add(plane);
                    var unlock = new CheckBox
                    {
                        Content = "Помог убить элементаля этой стихии, будучи настроенным на кольцо",
                        IsChecked = g.RingUnlocked, IsEnabled = g.RingPlane != null && g.Attuned
                    };
                    unlock.Click += (_,_) => Commit(() => g.RingUnlocked = unlock.IsChecked == true);
                    panel.Children.Add(unlock);
                }
                if (magic.Edition == 2014) AddLibraryActions(panel,g,magic,available);
            }
            if (g.Magic?.Consumable != true && item.Effects?.Effects.Any(x => x.When == ItemTrigger.Activated) == true)
                panel.Children.Add(Button("Активировать", () =>
                {
                    var effects = item.ActivationEffects(g.Attuned);
                    if (Auto.Effects) Commit(() => stats.Activate(item.Id, item.Name, false, effects), item.Name);
                    else Notice(SelfEffects.Describe(effects, "Примените вручную"));
                }, true, available));
            AddItemSpells(panel,g);
            if (!primary) return Box(item.Name,panel);
            var card = Box(item.Name,panel);
            card.MinHeight = 124;
            var layout = (StackPanel)card.Child!;
            layout.Children.Add(actions);
            card.Child = null;
            var trash = DeleteGear(g);
            trash.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetRow(trash,2);
            var tools = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing=6,
                Children = { arrows!,trash } };
            card.Child = FieldRow("*,60,Auto",layout,attackSlot,tools);
            if (compact)
            {
                ToolTip.SetTip(layout.Children[0],"Нажмите на карточку, чтобы открыть описание");
                card.Tapped += (_,args) =>
                {
                    if (args.Source is Control source && source.GetSelfAndVisualAncestors().TakeWhile(x => x!=card)
                        .Any(x => x is Avalonia.Controls.Button or CheckBox or TextBox or ComboBox)) return;
                    var details = Description();
                    details.Children.Insert(0,Text(item.Name,20,true));
                    if (Loadout2014.Block(S,g) is {} reason) details.Children.Add(Text(reason));
                    foreach (var line in properties) details.Children.Add(SheetDescription(line));
                    w.ShowSpellWindow(item.Name,details);
                };
            }
            return card;
        }
    }
}
