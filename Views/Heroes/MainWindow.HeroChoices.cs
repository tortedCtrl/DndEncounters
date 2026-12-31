using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class Wizard
    {
        private Library Lib => w._library;
        private readonly Dictionary<string,StackPanel> gearPickers = [];
        private Action<HomebrewItem>? quickAdd;
        internal void GearPicker(StackPanel target, Action<HomebrewItem> add)
        {
            page = target;
            quickAdd = add;
            GearLists();
        }

        private void Pick<T>(string title, CollectionFields<T> fields, Func<T, string> label, Action<T> select,
            Func<T, string>? description = null, bool expanded = false)
        {
            var panel = new StackPanel { Spacing = 8 };
            w.AddCollection(panel, fields, new(), (item, _) =>
            {
                var button = Btn(label(item), () =>
                {
                    if (quickAdd != null && item is HomebrewItem gear) quickAdd(gear);
                    else { select(item); Refresh(); }
                });
                if (description == null) return button;
                var preview = description(item);
                int pipe = preview.IndexOf(" | ", StringComparison.Ordinal);
                int start = item is CharacterOrigin { Source: not null } && pipe >= 0
                    ? preview.LastIndexOf('\n', pipe) + 1 : TextTable.Find(preview).FirstOrDefault()?.Start ?? -1;
                if (start is >= 0 and < 250) preview = preview[..start] + "Таблица в описании";
                if (preview.Length > 250) preview = preview[..250] + "…";
                return FieldRow("Auto,*", button, new TextBlock { Text = preview, TextWrapping = TextWrapping.Wrap, MaxHeight = 75 });
            }, () => w.Card("Нет вариантов", "Проверьте фильтры или создайте компонент выше."), maxListHeight: 295, batchSize: typeof(T) == typeof(HomebrewMagicItem) ? 50 : null);
            if (typeof(HomebrewItem).IsAssignableFrom(typeof(T)))
            {
                if (gearPickers.TryGetValue(title,out var previous)) expanded = previous.IsVisible;
                gearPickers[title] = panel;
            }
            page.Children.Add(w.Collapsible(title, panel, expanded));
        }

        private void AddConstructors()
        {
            Action<Guid?> Return(Action<Guid> assign) => id =>
            {
                if (id.HasValue) assign(id.Value);
                Show();
            };
            void CreateClass(bool subclass)
            {
                w.ShowClassEditor(null, subclass, finish: Return(id => AddClass(Lib.Classes.Single(c => c.Id == id))));
            }
            void Subclass()
            {
                var list = w.NewPage();
                list.Children.Add(w.Heading("Создать подкласс", "Выберите родительский класс Homebrew."));
                w.AddCollection(list, ClassFields(Lib.Classes), new(), (owner, _) =>
                    Btn(owner.Name, () => EditSubclass(owner)), () => w.Card("Нет классов Homebrew"));
                list.Children.Add(HeroRow(Btn("Создать вместе с классом", () => CreateClass(true)), Btn("Назад", Show)));
                w.SetPage(list);
            }
            void Spell()
            {
                var editor = w.NewPage();
                w.AddSpellEditor(editor, null, spell =>
                {
                    if (spell != null && SpellRules2014.Eligible(S, spell).FirstOrDefault(c =>
                        SpellRules2014.CanLearn(S, c, spell) && (spell.Level == 0 || !SpellRules2014.FreeList(c) ||
                        (Original?.Sheet?.Classes.Any(p => p.Name == c.Name && SpellRules2014.Rank(p) > 0) != true &&
                        SpellRules2014.CanPrepare(S,c,stats)))) is {} owner)
                    {
                        SpellRules2014.Learn(S, owner, spell);
                        if (spell.Level > 0 && SpellRules2014.FreeList(owner)) S.Prepared.Add(spell.Id);
                    }
                    Show();
                    if (spell?.Edition == 2024) w.ShowStatus("Заклинание 2024 сохранено только в библиотеку.", true);
                });
                w.SetPage(editor);
            }
            var row = HeroRow(
                Btn("Раса", () => w.ShowRaceEditor(null, Return(id => S.Race = Lib.Races.Single(r => r.Id == id)))),
                Btn("Предыстория", () => w.ShowBackgroundEditor(null, Return(id => SetBackground(Lib.Backgrounds.Single(b => b.Id == id))))),
                Btn("Черта", () => w.ShowFeatEditor(null, Return(id => { if (Training2014.Taken(S) < Training2014.FeatSlots(S)) S.Feats.Add(Lib.Feats.Single(f => f.Id == id)); }))),
                Btn("Класс", () => CreateClass(false)), Btn("Подкласс", Subclass),
                Btn("Заклинание", Spell),
                Btn("Предмет", () => w.CreateItem(Return(id =>
                    AddGear(Lib.Equipment.Cast<HomebrewItem>().Concat(Lib.MagicItems).Single(g => g.Id == id))))));
            page.Children.Add(w.Collapsible("＋ Создать компонент и вернуться", row, false));
        }

        private void EditSubclass(HomebrewClass owner)
        {
            var ids = owner.Subclasses.Select(x => x.Id).ToHashSet();
            w.ShowClassEditor(owner, true, finish: id =>
            {
                var updated = Lib.Classes.Find(x => x.Id == id);
                if (updated?.Subclasses.FirstOrDefault(x => !ids.Contains(x.Id)) is { } added)
                {
                    if (S.Classes.All(c => c.Custom?.Id != id)) AddClass(updated);
                    if (S.Classes.Find(c => c.Custom?.Id == id) is { } current)
                    {
                        current.Name = updated.Name;
                        current.Custom = updated;
                        current.Subclass = added.Name;
                        for (int i = 0; i < current.Level; i++)
                            current.Dice[i] = Math.Min(current.Die, current.Dice[i]);
                        if (current == S.Classes[0]) current.Dice[0] = current.Die;
                    }
                }
                Show();
            });
        }

        internal void AddGear(HomebrewItem item, int count = 1, Guid? origin = null)
        {
            S.Gear.Add(new Gear { Equipment = item as HomebrewEquipment, Magic = item as HomebrewMagicItem,
                Used = item is HomebrewMagicItem { ChargeLifetimeSeconds: > 0 } ? item.MaxCharges ?? 0 : 0,
                Quantity = count, FromBackground = origin, Spells = Lib.AllSpells.Where(s => s.Edition != 2024 &&
                    item.Spells.Any(entry => entry.Spell.Id == s.Id)).ToList() });
        }

        private void ChangeGrant(Guid? id)
        {
            if (Guid.TryParse(S.Get("Черта предыстории"), out var old)) S.Feats.RemoveAll(f => f.Id == old);
            S.Fields.Remove("Черта предыстории");
            S.Fields.Remove("Выбор черты предыстории");
            if (id == null || OriginCatalog.Books.Feats.FirstOrDefault(f => f.Id == id) is not { } granted) return;
            S.Fields["Выбор черты предыстории"] = granted.Name;
            if (S.Feats.Any(f => f.Id == id)) return;
            S.Feats.Add(granted);
            S.Fields["Черта предыстории"] = granted.Id.ToString();
        }

        private void SetBackground(HomebrewBackground? background)
        {
            if (S.Background?.Id == background?.Id) return;
            S.Gear.RemoveAll(g => g.FromBackground != null && g.FromBackground == S.Background?.Id);
            foreach (var key in S.Fields.Keys.Where(k => k.StartsWith($"Снаряжение/{S.Background?.Id}/")).ToArray()) S.Fields.Remove(key);
            ChangeGrant(null);
            foreach (var coin in Coins)
            {
                var key = "Стартовые монеты/" + coin;
                if (S.Fields.Remove(key, out var granted) && int.TryParse(granted, out int amount))
                    S.Fields[coin] = Math.Max(0, S.Number(coin) - amount).ToString();
            }
            S.Background = background;
            if (background == null) return;
            foreach (var line in Equipment2014.BackgroundItems(background))
            {
                var coin = Equipment2014.Purse(line);
                if (coin.HasValue)
                {
                    var (currency, amount) = coin.Value;
                    var key = "Стартовые монеты/" + currency;
                    S.Fields[key] = (S.Number(key) + amount).ToString();
                    S.Fields[currency] = (S.Number(currency) + amount).ToString();
                    continue;
                }
                var options = Equipment2014.StartingOptions(line).Take(2).ToList();
                if (options.Count != 1 || background.StartingEquipment.Any(x => x.Id == options[0].Id)) continue;
                AddGear(options[0], 1, background.Id);
                S.Gear.Last().OriginChoice = $"Снаряжение/{background.Id}/{line}";
            }
            if (background.GrantedFeat.HasValue) ChangeGrant(background.GrantedFeat);
            foreach (var item in background.StartingEquipment)
                if (Lib.Equipment.Concat(Equipment2014.Items).FirstOrDefault(x => x.Id == item.Id) is { } gear) AddGear(gear, item.Quantity, background.Id);
        }

        private void OriginOptions(CharacterOrigin item)
        {
            if (item.Source != null)
                page.Children.Add(w.Collapsible(item.Label, w.OriginDescription(item), false));
            var rules = item is HomebrewRace ? OriginRules2014.Selected(S) : item.Rules;
            if (rules == null) return;
            foreach (var option in rules.Options(S, item))
            {
                var current = S.Get(option.Key);
                if (option.Kind == OriginRules2014.OptionKind.Scheme && current == "") current = option.Values[0];
                var values = option.Kind == OriginRules2014.OptionKind.Expertise ? option.Values.Where(stats.Trained) : option.Values;
                Row(w.Field(option.Label, Choice(values.Prepend("—"), current, value => S.Fields[option.Key] = value == "—" ? "" : value)));
            }
        }

        private void Race()
        {
            if (S.Race is { } r)
            {
                Row(Btn($"{r.Name}  ×", () =>
                {
                    if (r.Subraces.Any(v => v.Name == S.Get("Подраса"))) S.Fields.Remove("Подраса");
                    S.Race = null;
                    Refresh();
                }));
                if (r.Subraces.Length > 0)
                    Row(w.Field("Подраса", Choice(r.Subraces.Select(x => x.Name).Prepend("—"), S.Get("Подраса"),
                        value => S.Fields["Подраса"] = value == "—" ? "" : value)));
                OriginOptions(r);
                if (r.Source == null) page.Children.Add(w.CreateFormattedTextBlock($"{r.Sizes} · {r.Speed} фт. · {r.Languages} · {r.AbilityIncrease}\n{r.Traits}\n{r.DisplayDescription()}"));
            }
            Pick("Выбрать расу", RaceFields(Lib.Races.Concat(OriginCatalog.Books.Races)), x => x.Label, x =>
            {
                if (S.Race?.Id != x.Id && S.Race?.Subraces.Any(v => v.Name == S.Get("Подраса")) == true)
                    S.Fields.Remove("Подраса");
                S.Race = x;
            }, x => x.DisplayDescription(), S.Race == null);

            if (S.Race is { Source: not null } selected && selected.Sizes.Contains(','))
            {
                var sizes = selected.Sizes.Split(',', StringSplitOptions.TrimEntries);
                Row(w.Field("Размер", Choice(sizes, S.Get($"Размер/{selected.Id}") is { Length: > 0 } size ? size : sizes[0],
                    value => S.Fields[$"Размер/{selected.Id}"] = value)));
            }

            if (Training2014.RaceFeat(S)) Feats();
        }

        private void Background()
        {
            if (S.Background is { } b)
            {
                Row(Btn($"{b.Name}  ×", () => { SetBackground(null); Refresh(); }));
                OriginOptions(b);
                if (b.FeatChoices.Length > 0)
                {
                    var choices = OriginCatalog.Books.Feats.Where(f => b.FeatChoices.Contains(f.Id)).ToArray();
                    Row(w.Field("Черта предыстории", Choice(choices.Select(f => f.Name).Prepend("—"),
                        S.Get("Выбор черты предыстории"), value => ChangeGrant(choices.FirstOrDefault(f => f.Name == value)?.Id))));
                }
                if (b.Source == null) page.Children.Add(w.CreateFormattedTextBlock($"{b.Skills} · {b.Tools} · {b.Languages}\n{b.Feature} {b.Personality}\n{b.Equipment}\n{b.DisplayDescription()}"));
                foreach (var missing in b.StartingEquipment.Where(x => !S.Gear.Any(g => g.Item.Id == x.Id)))
                    Note($"В инвентаре нет предмета «{missing.Name}» × {missing.Quantity}. Проверьте коллекцию.");
                Note("При смене предыстории заменится выданное ей снаряжение.");
            }
            Pick("Выбрать предысторию", BackgroundFields(Lib.Backgrounds.Concat(OriginCatalog.Books.Backgrounds.Where(x => !x.ReferenceOnly))), x => x.Label, SetBackground, x => x.DisplayDescription(), S.Background == null);

        }

        private void Abilities()
        {
            string[] methods = ["Ввести вручную", "Стандартный набор", "Покупка за 27 очков", "4к6 без меньшей"];
            page.Children.Add(Choice(methods, methods[(int)S.Method], value =>
            {
                S.Method = (ScoreMethod)Array.IndexOf(methods, value);
                S.ScoreDice = null;
                if (S.Method == ScoreMethod.Roll) HeroRules2014.RollAbilities(S);
                S.Scores = S.Method switch
                {
                    ScoreMethod.Standard => [.. HeroRules2014.Standard],
                    ScoreMethod.Buy => Enumerable.Repeat(8, 6).ToArray(),

                    _ => S.Scores
                };
            }));
            if (S.Method == ScoreMethod.Buy) Note($"Осталось очков · {27 - HeroRules2014.Cost(S.Scores)} из 27");
            if (S.Method == ScoreMethod.Roll) Note("4к6 без меньшей · " + string.Join(" · ", S.Scores));
            if (S.Method == ScoreMethod.Roll) Row(Btn("Бросить заново", () =>
            {
                HeroRules2014.RollAbilities(S);
                Refresh();
            }));
            Note("Распределите базовые значения. Добавляйте вручную только бонусы, которые ещё не учтены эффектами.");
            const string widths = "72,*,*,*";
            const int height = 46;
            Border Cell(string value)
            {
                var cell = w.Card(value);
                cell.Height = height;
                cell.Padding = new Avalonia.Thickness(4);
                cell.Child!.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
                cell.Child.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
                return cell;
            }
            TextBlock Header(string value) => new() { Text=value,TextAlignment=TextAlignment.Center,FontWeight=FontWeight.SemiBold };
            page.Children.Add(FieldRow(widths,Header("Хар."),Header("База"),Header("Поправка"),Header("Итог")));
            foreach (var index in Enumerable.Range(0, 6))
            {
                var name = MonsterRules.AbilityNames[index];
                var select = Ability(index);
                var bonus = Choice(Enumerable.Range(-10, 31).Select(n => n.ToString()), S.Increases[index].ToString(),
                    value => S.Increases[index] = int.Parse(value));
                select.Height = bonus.Height = height;
                page.Children.Add(FieldRow(widths,Cell(Training2014.Short(name)),select,bonus,
                    Cell($"{stats.Abilities[name]}  ({FormatModifier(stats.Mod(name))})")));

            }
        }

        private void ClassGear(HeroClass c)
        {
            page.Children.Add(w.Card("Начальное снаряжение · "+c.Name,c.Article?.Equipment ?? c.Custom?.Equipment ?? ""));
            if (c.Custom!=null) return;
            foreach(var (group,index) in StartingGear2014.Groups(c.Name).Select((g,i)=>(g,i)))
            {
                string key=$"Комплект/{c.Name}/{index}";
                var options=group.Where(b=>c.Name!="Жрец" || b.Title is not ("Кольчуга" or "Боевой молот") ||
                    Equipment2014.CanUse(S,StartingGear2014.Items(b.Slots[0]).Single())).ToList();
                var current=options.Find(b=>b.Title==S.Get(key));
                if (options.Count == 1)
                {
                    current = options[0];
                    if (!edit && !S.Fields.ContainsKey(key) && !S.Gear.Any(g => g.OriginChoice?.StartsWith(key + "/") == true))
                        StartingGear2014.Select(S, key, current);
                }
                else
                {
                    var select=Choice(options.Select(b=>b.Title).Prepend("—"),current?.Title ?? "—",
                        v=>StartingGear2014.Select(S,key,options.Find(b=>b.Title==v)));
                    page.Children.Add(w.Field(string.Join(" или ",options.Select(b=>b.Title)),select));
                }
                if(current==null) continue;
                foreach(var (slot,i) in current.Slots.Select((v,n)=>(v,n)))
                {
                    string id=key+"/"+i;
                    var items=StartingGear2014.Items(slot);
                    var gear=S.Gear.Find(g=>g.OriginChoice==id);
                    if (items.Length == 1)
                    {
                        if (gear == null) Row(Btn("Добавить · " + items[0].Name, () =>
                        {
                            AddGear(items[0], int.TryParse(slot.Split(':').Last(), out var count) ? count : 1);
                            S.Gear.Last().OriginChoice = id;
                            Refresh();
                        }));
                        continue;
                    }
                    var select=Choice(items.Select(e=>e.Name).Prepend("—"),gear?.Item.Name ?? "—",v=>
                    {
                        if(gear!=null) S.Gear.Remove(gear);
                        if(items.FirstOrDefault(e=>e.Name==v) is {} item)
                            S.Gear.Add(new Gear{Equipment=item,OriginChoice=id,Quantity=int.TryParse(slot.Split(':').Last(),out int count)?count:1});
                    });
                    page.Children.Add(w.Field((current.Slots.Length>1 ? $"{i+1}. " : "")+slot.Split(':')[0],select));
                }
            }
        }

        private void Inventory()
        {
            if (editHost == null) Fields(Coins);
            StartingGear();
            if (S.Classes.FirstOrDefault() is {} first) ClassGear(first);
            foreach (var g in S.Gear)
            {
                void Remove()
                {
                    if (g.OriginChoice != null) S.Fields.Remove(g.OriginChoice);
                    ArtifactRules.RemoveGear(S,g);
                    Refresh();
                }
                var quantity = Edit(g.Quantity.ToString(), v => { if (int.TryParse(v, out int n) && n > 0) g.Quantity = n; });
                quantity.Width = 85;
                var attune = Btn(g.Attuned ? "Снять настройку" : "Настроиться", () => { g.Attuned = !g.Attuned; Refresh(); }, g.Attuned);
                attune.IsVisible = g.Item.RequiresAttunement;
                attune.IsEnabled = HeroRules2014.CanAttune(S, g);
                bool allowed = Equipment2014.CanUse(S, g.Item);
                Row(w.Card(g.Item.Name,allowed ? g.Item.Category : "Нет владения · только хранение"),quantity,
                    w.GearControls(S,g,a => { a(); Refresh(); }),attune,w.Trash(Remove));
            }
            page.Children.Add(w.Heading("Добавить по разрешению мастера", "Дополнительное снаряжение и магические предметы"));
            GearLists();

        }

        private void GearLists()
        {
            Pick("Снаряжение", EquipmentFields(Lib.Equipment.Concat(Equipment2014.Items)), g => g.Name, g => AddGear(g), g =>
                $"{g.Category} · {(Equipment2014.Requirement(g) is { Length: > 0 } need ? "Владение · " + need : "Без владения")} · {g.Price} {g.Properties} {g.DisplayDescription()}", true);
            Pick("Магические предметы", MagicItemFields(Lib.MagicItems.Concat(MagicItems2014.Options)), g => g.Name, g => AddGear(g), g => g.DisplayDescription(), true);
        }

    }
}
