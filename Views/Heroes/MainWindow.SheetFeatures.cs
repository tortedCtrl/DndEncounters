using Avalonia.Controls;
using static DndEncounters.SelfParameter;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void Resources(StackPanel? container = null)
        {
            var pools = HeroRules2014.Pools(S, stats);
            var panel = Stack();
            foreach (var p in pools)
            {
                int used = S.Used.GetValueOrDefault(p.Name);
                panel.Children.Add(HeroRow(Button($"{p.Name}   ·   {Math.Max(0, p.Max-used)}/{p.Max}", () => ResourceHelp(p)),
                    Button("−", () => Commit(() => S.Used[p.Name] = used + 1), enabled: used < p.Max),
                    Button("+", () => Commit(() => S.Used[p.Name] = used - 1), enabled: used > 0)));
            }
            if (pools.Count > 0) (container ?? body).Children.Add(Box("Ресурсы персонажа", panel));
        }

        private void OpenRest()
        {
            var panel = Stack();
            void Select(bool full)
            {
                panel.Children.Clear();
                panel.Children.Add(Text("Отдых",24,true));
                panel.Children.Add(HeroRow(Button("☼  Короткий",() => Select(false),!full),
                    Button("☾  Продолжительный",() => Select(true),full)));
                var copy = hero.CopyForEditing();
                var view = new SheetView(w,copy,tab) { stats = new HeroStats(copy.Sheet!) };
                view.Rest(full,panel);
            }
            Select(false);
            w.ShowSpellWindow("Отдых",panel, modal: true);
        }

        private void Rest(bool full,StackPanel panel)
        {
            panel.Children.Add(Text(full ? "Не менее 8 часов отдыха. Лёгкая активность допускается до 2 часов." :
                "Не менее 1 часа без напряжённой деятельности. Можно потратить кости хитов на лечение."));
            panel.Children.Add(Text("Восстановление ресурсов",17,true));
            var pools = HeroRules2014.Pools(S,stats).Where(p => full || p.ShortRest);
            foreach (var pool in pools)
                panel.Children.Add(Text($"{pool.Name}  ·  {pool.Max-S.Used.GetValueOrDefault(pool.Name)} / {pool.Max} → {pool.Max}"));
            panel.Children.Add(Text($"Кости хитов  {S.Classes.Sum(c => c.Level - c.Spent)}/{S.Level}",16,true));
            if (ClassAbilities2014.RestTempHp(S,stats) is > 0 and var hp)
                panel.Children.Add(Text($"Небесное сопротивление · {hp} временных хитов после отдыха"));
            var arcane = new int[9];
            var natural = new int[9];
            var dice = new List<HeroClass>();
            if (full)
            {
                panel.Children.Add(Text($"Восстановятся хиты до {stats.Maximum}, все ячейки, классовые ресурсы и до {Math.Max(1, S.Level/2)} потраченных костей хитов, начиная с больших. Временные хиты исчезнут."));
                panel.Children.Add(Text("Не чаще раза за 24 часа. На начало отдыха нужен хотя бы 1 хит. Проверьте длительность эффектов вручную."));
            }
            else
            {
                if (S.UsedPact.Any(n => n > 0)) panel.Children.Add(Text("Восстановятся ячейки договора."));
                panel.Children.Add(Text("Выберите кости для лечения · к каждой прибавляется модификатор Телосложения."));
                foreach (var c in S.Classes)
                {
                    var count = Text("");
                    void Update() => count.Text = $"{dice.Count(x => x == c)} из {c.Level - c.Spent}";
                    Update();
                    panel.Children.Add(HeroRow(Text($"{c.Name} · к{c.Die}"), Button("−", () => { dice.Remove(c); Update(); }), count,
                        Button("+", () => { if (dice.Count(x => x == c) < c.Level - c.Spent) dice.Add(c); Update(); })));
                }
                ChooseRecovery(arcane, HeroRules2014.Recovery(S), "Магическое восстановление волшебника · раз в день");
                ChooseRecovery(natural, HeroRules2014.NaturalRecovery(S), "Естественное восстановление друида · раз до длительного отдыха");
                void ChooseRecovery(int[] recovery, int budget, string name)
                {
                    if (budget == 0) return;
                    panel.Children.Add(Text($"{name} · сумма кругов до {budget}, каждый круг не старше 5-го."));
                    foreach (var i in Enumerable.Range(0, 5).Where(i => S.UsedSlots[i] > 0))
                    {
                        var count = Text("0");
                        panel.Children.Add(HeroRow(Text($"{i+1} круг"),
                            Button("−", () => { if (recovery[i] > 0) count.Text = (--recovery[i]).ToString(); }), count,
                            Button("+", () =>
                            {
                                if (arcane[i] + natural[i] < S.UsedSlots[i] && recovery.Select((n,j) => n*(j+1)).Sum() + i + 1 <= budget)
                                    count.Text = (++recovery[i]).ToString();
                            })));
                    }
                }
            }
            var before = w.SheetHeroes.Single(x => x.Id == hero.Id);
            if (full && ClassAbilities2014.Level(S,"Лунное чародейство") > 0)
            {
                var phase = w.Select(Metamagic2014.Phases,Metamagic2014.Moon);
                phase.SelectedItem = Metamagic2014.Phase(S);
                phase.SelectionChanged += (_,_) => S.Fields[Metamagic2014.Moon] = phase.SelectedItem as string ?? "";
                panel.Children.Add(w.Field(Metamagic2014.Moon,phase));
            }
            if (full && S.Classes.Any(SpellRules2014.Prepares))
            {
                var preparation = Stack();
                w.SpellSelection(preparation, S, before.Sheet, true, () => { });
                panel.Children.Add(w.Collapsible("Изменить подготовленные заклинания", preparation, false));
            }
            panel.Children.Add(HeroRow(Button("Завершить отдых", () =>
            {
                if (!HeroRules2014.Rest(S, full, arcane, natural)) { Notice("Проверьте хиты и выбранные ячейки."); return; }
                var rolls = new List<string>();
                foreach (var c in dice)
                {
                    int roll = Random.Shared.Next(1, c.Die + 1);
                    rolls.Add($"к{c.Die} → {roll}");
                    c.Spent++;
                    stats.ChangeHealth(Math.Max(0, roll + stats.Mod("Телосложение")), false);
                }
                stats.Sync(hero);
                if (!w.SaveSheet(hero)) { w.ShowSheet(w.SheetHeroes.Single(h => h.Id == hero.Id)); Notice("Отдых не сохранён."); return; }
                CloseDialog(panel);
                w.ShowSheet(hero,tab);
                var report = HeroRules2014.RestChanges(before.Sheet!, S).Concat(rolls).ToList();
                Info("Отдых завершён", report.Count == 0 ? "Изменений нет. Запасы уже полны." : string.Join("\n",report));
            }, true)));

        }

        private void Traits()
        {
            var lines = new List<string> { $"Размер · {stats.SizeName}    {S.Race?.CreatureType}    {S.Race?.OtherMovement}",
                $"Языки · {S.Race?.Languages}  {S.Background?.Languages}  {S.Get("Языки")}  {S.Get("Знание языков")}  {string.Join(", ", S.Gear.Where(MagicItems2014.RingActive).Select(g => g.RingPlane switch { "Вода" => "Акван", "Воздух" => "Ауран", "Земля" => "Терран", _ => "Игнан" }).Distinct())}",
                $"Инструменты · {S.Background?.Tools}  {S.Get("Инструменты")}" };
            foreach (string k in new[] { "Оружие", "Доспехи", "Другие владения", "Особые чувства", "Особенности происхождения" })
                if (S.Get(k).Length > 0) lines.Add($"{k} · {S.Get(k)}");
            foreach (var c in S.Classes)
                lines.Add(c != S.Classes[0] ? c.Article?.Multiclass ?? c.Custom!.Multiclass :
                    c.Article?.Proficiencies ?? $"{c.Custom!.Armor} · {c.Custom.Weapons} · {c.Custom.Tools}");
            foreach (var c in S.Classes.Where(c => Equipment2014.SubclassGrants(c).Length > 0))
                lines.Add($"{c.Subclass} · {Equipment2014.SubclassGrants(c).Replace(";", ", ")}");
            foreach (var t in Equipment2014.ToolChoices(S).Where(t => S.Get(t.Key).Length > 0))
                lines.Add($"{t.Label} · {S.Get(t.Key)}");
            foreach (var p in new[] { Speed, Sense })
                foreach (var choice in SelfEffects.Parameters[p].Choices!)
                {
                    int value = stats.Value(p, choice == "Тёмное зрение" ? stats.Darkvision : stats.Movement(choice), choice);
                    if (value != 0 && choice != "Ходьба") lines.Add($"{choice} · {value} фт.");
                }
            if (ClassAbilities2014.Level(S,"Плут") >= 14) lines.Add("Слепое чутьё · 10 фт. при наличии слуха");
            foreach (var key in stats.Effects.Where(e => e.Parameter == Custom).Select(e => e.Choice).Distinct())
                lines.Add($"{key} · {stats.Value(Custom, 0, key)}");
            var summary = SheetDescription(string.Join("\n", lines));
            if (stats.Effects.Count > 0) body.Children.Add(Box("Эффекты", SheetDescription(SelfEffects.Describe(stats.Effects, "Действуют сейчас"))));
            body.Children.Add(editor == null
                ? Box("Чувства и владения", summary)
                : Box("Чувства и владения", editor.EditTraits(),
                    w.Collapsible("Сводка с учётом эффектов", summary, false)));
        }

        private Control SheetDescription(string text) => text.Contains("**") || TextTable.Find(text).Any()
            ? new Border { Background = w.ThemeBrush("CardBrush"), Child = w.CreateFormattedTextBlock(text) }
            : new SelectableTextBlock
            {
                Text = text, Foreground = Ink, FontFamily = new Avalonia.Media.FontFamily("Georgia"),
                FontSize = 14, TextWrapping = Avalonia.Media.TextWrapping.Wrap, LineHeight = 19.04
            };

        private TabControl? classTabs;
        private Action<object, string, Func<Action, StackPanel>>? openClass;

        private void OpenClass(HeroClass c)
        {
            const string backLabel = "← К умениям";
            if (classTabs == null || w.ContentHost.Content != classTabs)
            {
                w.ContentHost.Content = null;
                classTabs = w.ArticleTabs(page,"IV   Умения",out openClass);
                w.ContentHost.Content = classTabs;
            }
            openClass!(c,c.Name,back =>
            {
                if (c.Article is {} article) return w.ClassArticlePage(article,back,backLabel);
                var detail = w.NewPage();
                detail.Children.Add(w.ActionButton(backLabel,back));
                detail.Children.Add(w.Heading(c.Name,"Homebrew · D&D 2014"));
                w.ClassDetails(detail,c.Custom!,true);
                return detail;
            });
        }

        private void Features()
        {
            Resources();
            var name = w.Input("Название");
            var max = w.Input("Максимум");
            var mode = w.Select(["Длительный", "Короткий и длительный"], "Отдых");
            mode.SelectedIndex = 0;
            var extra = Stack(FieldRow("2*,*,2*", name, max, mode), Button("Добавить ресурс", () =>
            {
                var key = name.Text?.Trim() ?? "";
                if (key.Length == 0 || !int.TryParse(max.Text, out int n) || n < 1 ||
                    HeroRules2014.Pools(S, stats).Any(x => x.Name == key))
                { Notice("Укажите уникальное название и положительный максимум."); return; }
                Commit(() => S.ExtraPools.Add(new(key, n, mode.SelectedIndex == 1)));
            }));
            foreach (var pool in S.ExtraPools)
                extra.Children.Add(w.ConfirmHeroAction($"Убрать · {pool.Name}", () => Commit(() =>
                {
                    S.ExtraPools.Remove(pool);
                    S.Used.Remove(pool.Name);
                })));
            body.Children.Add(Box("Пользовательские ресурсы", extra));
            foreach (var origin in new CharacterOrigin?[] { S.Race, S.Background }.Concat(S.Feats).OfType<CharacterOrigin>())
            {
                var panel = Stack(origin.Source == null ? SheetDescription(origin.DisplayDescription()) :
                    new Border { Background = w.ThemeBrush("CardBrush"), Padding = new Avalonia.Thickness(10),
                        Child = w.OriginDescription(origin) });
                if (origin is HomebrewRace race) panel.Children.Add(SheetDescription(race.Traits));
                if (origin is HomebrewBackground { Source: null } b) panel.Children.Add(SheetDescription($"{b.Feature}\n{b.Personality}"));
                if (origin is HomebrewFeat feat)
                {
                    var actions = FeatActions2014.Actions(feat, S, stats).ToArray();
                    var open = Button(actions.All(x => x.Effect == FeatEffect.Reference) ? "Как работает" : "Активировать",
                        () => OpenFeat(feat, actions), true);
                    body.Children.Add(FieldRow("*,Auto", w.Collapsible(feat.Label, panel, false), open));
                }
                else
                {
                    body.Children.Add(origin.Source == null ? Box(origin.Name, panel) : w.Collapsible(origin.Label, panel, false));
                }
            }
            foreach (var c in S.Classes)
            {
                body.Children.Add(Button($"Класс · {c.Name} ↗", () => OpenClass(c)));
                var panel = Stack();
                foreach (var group in Progression2014.Groups(c,S))
                    foreach (var option in group.Chosen(S,c))
                        panel.Children.Add(Button(group.Title + " · " + option.Name,() => ClassAction(c,new(option.Name,option.Text),group.Title)));
                foreach (var (n,feature) in ClassAbilities2014.Known(c))
                {
                    var ability = Button($"{n} · {ClassAbilities2014.Label(feature.Name)}" + (feature.Optional ? " (вариант)" : ""),
                        () => ClassAction(c,feature));
                    ability.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
                    ability.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left;
                    panel.Children.Add(ability);
                }
                body.Children.Add(Box($"{c.Name}  ·  {c.Subclass}", panel));
            }
            Traits();
        }

        private Action? flushHistory;
        private void History()
        {
            var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            bool dirty = false;
            void Flush()
            {
                timer.Stop();
                if (!dirty) return;
                var copy = hero.CopyForEditing();
                if (!w.SaveSheet(copy)) { Notice(w._status?.Text ?? "Не удалось сохранить личность"); return; }
                S.Revision = copy.Sheet!.Revision;
                dirty = false;
            }
            timer.Tick += (_,_) => Flush();
            flushHistory = Flush;
            body.DetachedFromVisualTree += (_,_) => Flush();
            void Update(string key,string value)
            {
                if (S.Get(key) == value) return;
                S.Fields[key] = value;
                if (editor != null) return;
                dirty = true;
                timer.Stop();
                timer.Start();
            }
            Control Field(string key,bool multi = false)
            {
                var input = w.Input(key,multi,S.Get(key));
                input.TextChanging += (_,_) => Update(key,input.Text ?? "");
                input.LostFocus += (_,_) => Flush();
                return multi ? Box(key,input) : w.Field(key,input);
            }
            var alignment = w.Select(Alignments.Append(S.Get("Мировоззрение")).Distinct(),"Мировоззрение");
            alignment.SelectedItem = S.Get("Мировоззрение");
            alignment.SelectionChanged += (_,_) =>
            {
                if (alignment.SelectedItem is string value) Update("Мировоззрение",value);
            };
            var portrait = Stack(w.Field("Мировоззрение",alignment));
            foreach (var group in PortraitFields.Chunk(3))
                portrait.Children.Add(FieldRow(string.Join(",",group.Select(_ => "*")),group.Select(k => Field(k)).ToArray()));
            body.Children.Add(Box("Портрет",portrait));
            foreach (var key in Biography) body.Children.Add(Field(key,true));
        }
    }
}
