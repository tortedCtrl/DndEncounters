using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static DndEncounters.SelfParameter;
using static DndEncounters.Training2014;
using Avalonia.Controls.Documents;

namespace DndEncounters;

public partial class MainWindow
{
    private Action? _refreshSheet;
    private Guid? _shownHero;
    private void ShowSheet(Hero hero, int tab = 0, bool celebrate = false)
    {
        if (_shownHero != hero.Id) ToastPanel.Children.Clear();
        _shownHero = hero.Id;
        _battleSheetTab = tab;
        new SheetView(this, hero.CopyForEditing(), tab).Render(celebrate);
    }

    private sealed partial class SheetView(MainWindow w, Hero hero, int tab, Wizard? editor = null)
    {
        private CollectionSelection filters = new() { Sort = { Index = tab == 2 ? 1 : 0 } };
        private CharacterSheet S => hero.Sheet!;
        private HeroStats stats = null!;
        private StackPanel body = null!;
        private StackPanel page = null!;
        private IBrush Ink => w.ThemeBrush("TextBrush");
        private IBrush Red => w.ThemeBrush("SheetAccent");
        private IBrush Gold => w.ThemeBrush("SheetLine");
        private IBrush Paper => w.ThemeBrush("SheetPaper");
        private TextBlock Text(string text, double size = 14, bool title = false) => new()
        {
            Text = text, Foreground = title ? Red : Ink, FontFamily = new FontFamily("Georgia"),
            FontSize = size, FontWeight = title ? FontWeight.Bold : FontWeight.Normal,
            TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.36
        };
        private static StackPanel Stack(params Control[] controls)
        {
            var p = new StackPanel { Spacing = 6 };
            foreach (var control in controls) p.Children.Add(control);
            return p;
        }
        private Border Box(string heading, params Control[] children) => new()
        {
            BorderBrush = Gold, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10, 2, 10, 2),
            Background = Paper, Padding = new Thickness(11, 9), Child = Stack([Text(heading.ToUpperInvariant(), 12, true), .. children])
        };
        private Button Button(string label, Action click, bool filled = false, bool enabled = true)
        {
            var b = new Button
            {
                Content = Text(label, 14), Background = filled ? w.ThemeBrush("SheetMark") : Paper,
                BorderBrush = filled ? Red : Gold, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3), Padding = new Thickness(9, 5), IsEnabled = enabled,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            b.Click += (_, _) => click();
            return b;
        }
        private void Notice(string message) => w.ShowToast(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 16 });

        private readonly List<(EncounterMember Member,SelfEffect Effect)> pendingConditions = [];

        private void QueueCondition(SelfEffect effect,Targeting? rules)
        {
            if (w._sheetBattle?.Combat is not {} state || !Auto.Effects || editor != null) return;
            var actor = state.Heroes.Single(m => m.HeroId == hero.Id);
            var targets = Combatants(state).Where(m => rules?.Group == TargetGroup.Self ? m == actor :
                w._targets.GetValueOrDefault(actor.Id)?.Contains(m.Id) == true).ToArray();
            if (targets.Length == 0 || rules != null && (!rules.AcceptsCount(targets.Length) || targets.Any(t => !rules.Allows(actor,t))))
                throw new ArgumentException("Выберите подходящие цели в шапке боевого листа.");
            foreach (var target in targets) pendingConditions.Add((target,effect));
        }

        private void QueueSpellConditions(HomebrewSpell spell)
        {
            if (spell.TargetConditions == null || !Auto.Effects) return;
            foreach (var effect in spell.TargetConditions.Effects)
            {
                if (spell.Target == SelfCast.TargetName || spell.Targeting?.Group == TargetGroup.Self)
                    stats.Activate(Guid.NewGuid(),spell.Name,false,[effect]);
                else QueueCondition(effect,spell.Targeting);
            }
        }

        private void Commit(Action change, string? message = null, Func<string>? report = null, Hero[]? recipients = null)
        {
            if (editor != null)
            {
                try { editor.Change(change); }
                catch (ArgumentException ex) { Notice(ex.Message); }
                return;
            }
            pendingConditions.Clear();
            var old = w.SheetHeroes.Single(x => x.Id == hero.Id);

            int pending = S.Checks.Count;
            int spent = S.UsedSlots.Sum() + S.UsedPact.Sum();
            WildMagic2014.Check? wild = null;
            try
            {
                change();
                if (S.UsedSlots.Sum() + S.UsedPact.Sum() > spent)
                    wild = WildMagic2014.Spend(S,Auto);
                new HeroStats(S).Sync(hero);
                var saved = hero.CopyForEditing();
                string? error = recipients is { Length: > 0 } ? w.SaveHealing([saved,..recipients]) :
                    w.SaveSheet(saved) ? null : w._status?.Text ?? "Ошибка сохранения";
                if (error != null)
                {
                    w.ShowSheet(w.SheetHeroes.Single(x => x.Id == hero.Id), tab);
                    Notice(error);
                    return;
                }
                S.Revision = saved.Sheet!.Revision;
                if (pendingConditions.Count > 0 && w._sheetBattle is {} battle)
                {
                    var updates = pendingConditions.SelectMany(pair => CombatConditions.ApplyEffects(pair.Member,[pair.Effect])).ToList();
                    w.SaveCombat(battle);
                    var current = w.SheetHeroes.Single(h => h.Id == hero.Id).Sheet!;
                    S.Revision = current.Revision;
                    S.Conditions = new(current.Conditions);
                    S.ConditionEnds = new(current.ConditionEnds);
                    Notice(string.Join("\n",updates));
                }
            }
            catch (ArgumentException ex) { w.ShowSheet(old, tab); Notice(ex.Message); return; }
            Redraw(hero);
            if (wild != null) ShowWildMagic(wild);
            if (Life2014.Dead(S) && !Life2014.Dead(old.Sheet!)) Death();
            if (S.Used.GetValueOrDefault(Life2014.Endurance) > old.Sheet!.Used.GetValueOrDefault(Life2014.Endurance))
                Notice("Непоколебимая стойкость · у героя остался 1 хит.");
            foreach (var name in new[] {"Бессмертный страж","Сила могилы"})
                if (S.Used.GetValueOrDefault(name) > old.Sheet!.Used.GetValueOrDefault(name) && S.Current == 1) Notice(name + " · остался 1 хит");
            if (S.Number("Проверки непреклонной ярости") > old.Sheet!.Number("Проверки непреклонной ярости"))
                Notice("Непреклонная ярость · " + (S.Current == 1 ? "успех" : "провал"));
            if (report != null) message = report();
            if (message != null) Notice(message);
            if (S.Number(ClassAbilities2014.Ward) != old.Sheet!.Number(ClassAbilities2014.Ward))
                Notice($"Магическая защита · {old.Sheet.Number(ClassAbilities2014.Ward)} → {S.Number(ClassAbilities2014.Ward)}");
            if (S.Checks.Count <= pending) return;
            if (Auto.RollConcentration)
            {
                var current = new HeroStats(S);
                D20("Концентрация · ТЕЛ", current.ConcentrationBonus, S.Checks[pending],
                    current.ConcentrationAdvantage, concentration: true, automaticCheck: pending);
            }
            else Notice($"Концентрация · совершите спасбросок ТЕЛ, СЛ {S.Checks.Last()}.");
        }

        private SheetAutomation Auto => w._store.Automation;
        private void Redraw(Hero current)
        {
            if (w._pageScroll is not {} scroll || scroll.Content != page) return;
            flushHistory?.Invoke();
            var offset = scroll.Offset;
            new SheetView(w, current.CopyForEditing(), tab) { filters = filters, packFilters = packFilters }.Render(false, page);
            scroll.UpdateLayout();
            scroll.Offset = offset;
        }

        private Button Roll(string label, int bonus, int? dc = null, bool advantage = false, bool check = false, bool initiative = false, TextBox? toolDc = null, string? caption = null, string? ability = null)
        {
            var b = Button($"{label}   {FormatModifier(bonus)}", () =>
            {
                bool concentration = dc.HasValue;
                int? target = dc;
                var dcField = toolDc;
                if (check && Auto.CheckResults && !Auto.AutomaticSuccess && !string.IsNullOrWhiteSpace(dcField?.Text))
                {
                    if (!int.TryParse(dcField.Text, out int n) || n < 0) { Notice("СЛ должна быть целым числом от нуля."); return; }
                    target = n;
                }
                if ((check || concentration) && Auto.AutomaticSuccess)
                {
                    string success = $"{label} · Успех без броска · домашнее правило";
                    if (concentration) Commit(() => S.Checks.RemoveAt(0), success);
                    else Notice(success);
                    return;
                }
                D20(caption ?? label,bonus,target,advantage,concentration,initiative,ability:ability);
            });
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (check && dc == null && toolDc == null)
            {
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Padding = new Thickness(3, 5);
                b.BorderThickness = new Thickness(0,0,0,1);
                b.CornerRadius = new CornerRadius(0);
                b.Content = FieldRow("*,Auto", Text(label), Text(FormatModifier(bonus), 15, true));
            }
            return b;
        }

        public void Render(bool celebrate, StackPanel? reuse = null, CharacterSheet? previous = null)
        {
            Loadout2014.Normalize(S);
            foreach (var gear in S.Gear) MagicItems2014.Refresh(gear);
            SpellRules2014.Sync(S, w._library.AllSpells);
            stats = new(S);
            page = reuse ?? w.NewPage(sheet:true);
            page.Children.Clear();
            w._refreshSheet = editor == null && tab < 5 ? () => Redraw(hero) : null;
            page.HorizontalAlignment = HorizontalAlignment.Stretch;
            page.Spacing = 10;
            w._status = w.EditorNote();
            w._status.IsVisible = false;
            page.Children.Add(w._status);
            if (stats.InvalidDice) w.ShowStatus("Пропущен эффект с более чем 1000 костей. Измените компонент в конструкторе.", true);
            string classes = string.Join("  /  ", S.Classes.Select(c => $"{c.Name} {c.Level}  {c.Subclass}"));
            var identity = Stack(Text(hero.Name, 31, true), Text(classes, 17),
                Text(string.Join("   ·   ", new[] { S.Race?.Name ?? S.Get("Раса"), S.Get("Подраса"), S.Background?.Name ?? S.Get("Предыстория"),
                    S.Get("Мировоззрение"), S.Get("Игрок") }.Where(x => x.Length > 0))));
            body = Stack();
            body.Spacing = 12;
            var portrait = w.TryLoadBitmap(hero.ImagePath);
            var crest = portrait == null ? (Control)Text("  ✦", 45, true) :
                new Image { Source = portrait, Height = 90, Width = 80, Stretch = Stretch.UniformToFill };
            var level = Box("Уровень", Text(S.Level.ToString(), 30, true), Text($"{S.Number("Опыт")} XP", 12));
            foreach (var line in ((StackPanel)level.Child!).Children.OfType<TextBlock>())
                line.TextAlignment = TextAlignment.Center;
            if (editor == null && w._sheetBattle is {} battle && battle.ActiveCombat.Heroes.Find(m => m.HeroId == hero.Id) is {} actor)
            {
                w._sheetTabs[actor.Id] = tab;
                page.Children.Add(w.BattleTabs(battle,actor));
                body.Children.Add(FieldRow("82,*,*,155",crest,identity,Stack(w.TeamButton(battle,actor),w.TargetPicker(battle,actor)),level));
            }
            else if (editor == null) body.Children.Add(FieldRow("82,*,155", crest, identity, level));
            else
            {
                body.Children.Add(editor.SaveRow());
                body.Children.Add(FieldRow("*,155",editor.Editor(0),level));
            }
            var edit = Button("✎", () => EditHere(tab switch { 1 => 7, 2 => 8, 3 => 4, 4 => 9, _ => 0 }));
            ToolTip.SetTip(edit, "Изменить лист");
            var rest = Button("☼ ☾  Отдых",OpenRest,enabled:!Life2014.Dead(S));
            if (editor == null) body.Children.Add(FieldRow("Auto,*",HeroRow(edit,rest,Button("✦ Повысить уровень",LevelUp,true,S.Level < 20 && !Life2014.Dead(S))), Status()));
            else body.Children.Add(Status());
            if (Life2014.Dead(S)) body.Children.Add(Box("Герой погиб",Button("Вернуть к жизни",Death)));
            var tabs = SheetTabs;
            if (tab < 5) body.Children.Add(HeroRow(tabs.Select((name, i) => Button(name, () => { if (editor == null) { flushHistory?.Invoke(); w.ShowSheet(hero,i); } else editor.ChangeTab(i); }, i == tab)).ToArray()));
            if (tab < 5 && S.Checks.Count > 0)
                body.Children.Add(Box("Требуется проверка концентрации", HeroRow(
                    Roll($"ТЕЛ · СЛ {S.Checks[0]}", stats.ConcentrationBonus, S.Checks[0], stats.ConcentrationAdvantage),
                    Button($"Проверено · осталось {S.Checks.Count}", () => Commit(() => S.Checks.RemoveAt(0))),
                    Button("Завершить концентрацию", () => Commit(stats.EndConcentration)))));
            if (tab < 5 && S.Active.Count > 0)
                body.Children.Add(Box("Активные эффекты · нажмите для завершения", HeroRow(S.Active.Select(a =>
                    Button($"{(a.Concentration ? "✦ " : "")}{a.Name}  ×", () => Commit(() =>
                    {
                        if (a.Concentration) stats.EndConcentration();
                        else ArtifactRules.EndEffect(S,a.Id);
                    }))).ToArray())));
            if (editor != null)
            {
                body.Children.Add(editor.Editor(-1));
                if (tab == 1) body.Children.Add(editor.Editor(7));
                if (tab == 2) body.Children.Add(editor.Editor(8,true));
                if (tab == 3)
                    foreach (var section in new[] {4,1,2}) body.Children.Add(editor.Editor(section));
            }
            switch (tab)
            {
                case 0: Main(); break;
                case 1: Equipment(); break;
                case 2: Spells(); break;
                case 3: Features(); break;
                case 4: History(); break;

            }
            if (editor != null) body.Children.Add(editor.SaveRow());
            var paper = new Border
            {
                Background = w.ThemeBrush("SheetBase"), BorderBrush = Gold, BorderThickness = new Thickness(2),
                Padding = new Thickness(6), Child = new Border { Child = body, BorderBrush = Red,
                    Padding = new Thickness(18), BorderThickness = new Thickness(1) }
            };
            page.Children.Add(paper);
            if (reuse == null) w.SetPage(page, ScreenLevel.Sheet);

        }

        private void Main()
        {
            var dc = S.Classes.Where(c => SpellRules2014.CanCast(c) && c.Casting.Length > 0)
                .Select(c => stats.Value(SpellSaveDc, 8 + stats.Mastery + stats.Mod(c.Casting))).Distinct().ToArray();
            Metrics(dc);
            if (editor != null) body.Children.Add(editor.Editor(10));
            var abilities = MonsterRules.AbilityNames.Select((a,index) =>
            {
                var mod = Text(FormatModifier(stats.Mod(a)), 27, true);
                mod.TextAlignment = TextAlignment.Center;
                var score = Text(stats.Abilities[a].ToString(), 17);
                score.TextAlignment = TextAlignment.Center;
                var badge = new Border { CornerRadius = new CornerRadius(18), Width = 48, Background = w.ThemeBrush("SheetBase"),
                    BorderBrush = Gold, BorderThickness = new Thickness(1), Child = score };
                var btn = Roll(Short(a), stats.Check(a), check: true, caption: "Бросок на " + Accusative(a), ability:a);
                var title = Text(Short(a), 13, true);
                title.TextAlignment = TextAlignment.Center;
                if (editor != null)
                {
                    var value = editor.Ability(index);
                    ToolTip.SetTip(value,"Базовое значение · " + a);
                    return (Control)Box(Short(a),mod,value);
                }
                btn.BorderThickness = new Thickness(1,2,1,1);
                btn.CornerRadius = new CornerRadius(12,12,24,24);
                btn.Padding = new Thickness(6,9);
                btn.Content = Stack(title, mod, badge);
                ToolTip.SetTip(btn, $"{a} · проверка {FormatModifier(stats.Check(a))}");
                return btn;
            }).ToArray();
            body.Children.Add(FieldRow("*,*,*,*,*,*", abilities));
            if (editor != null)
            {
                body.Children.Add(editor.Editor(3));
                body.Children.Add(editor.Editor(5));
                body.Children.Add(editor.Editor(6));
            }
            var saves = Stack();
            foreach (var a in MonsterRules.AbilityNames)
            {
                bool advantage = stats.AdvantageOnSave(a);
                saves.Children.Add(Roll(Mark(a) + Short(a) + (advantage ? " ↑" : ""),stats.Saving(a),
                    advantage:advantage, check:true, caption:"Спасбросок " + Genitive(a), ability:a));
                if (!advantage && stats.AdvantageOnSave(a,true))
                    saves.Children.Add(Roll(Short(a) + " против эффекта ↑",stats.Saving(a),
                        advantage:true,check:true,caption:"Спасбросок " + Genitive(a) + " против эффекта",ability:a));
            }
            var left = Stack(Box("Спасброски",saves), Senses());
            var skills = Box("Навыки", MonsterRules.SkillAbilities.Keys.Order().Select(k => Roll(Mark(k) + SkillLabel(k), stats.SkillBonus(k),
                advantage: stats.Dancing && k == "Акробатика", check: true, caption: "Проверка · " + SkillLabel(k), ability:MonsterRules.SkillAbilities[k])).ToArray());
            var right = Stack(Health());
            body.Children.Add(FieldRow("1*,1.25*,1.38*", left, right, skills));
            Resources(right);

        }

        private string Mark(string name) => stats.Expert(name) ? "◆  " : stats.Trained(name) ? "●  " : "○  ";

        private Control Health()
        {
            var amount = w.Input("Хиты", "1");
            var type = w.Select(["Без типа", .. DamageTypes.All.Select(d => d.Name)], "Тип урона");
            type.SelectedIndex = 0;
            void Apply(Action<int> change)
            {
                if (!int.TryParse(amount.Text, out int n) || n < 0) { Notice("Укажите целое число от нуля."); return; }
                Commit(() => change(n));
            }
            var critical = new CheckBox { Content = "Критический удар", IsVisible = S.Current == 0 };
            var saves = Stack(Text($"Кости хитов   {string.Join("  ·  ", S.Classes.Select(c => $"{c.Level-c.Spent}/{c.Level}к{c.Die}"))}",14,true),
                Text("Спасброски от смерти",14,true));
            Control Counter(string label,int value,bool success)
            {
                void Adjust(int delta) => Commit(() => Life2014.AdjustSave(S,success,delta,Auto.RiseAfterSaves));
                return FieldRow("*,Auto,Auto",Text($"{label}  {value}/3"),
                    Button("−",()=>Adjust(-1),enabled:S.Current==0 && value>0),
                    Button("+",()=>Adjust(1),enabled:Life2014.Dying(S)));
            }
            saves.Children.Add(Counter("Успехи",S.Successes,true));
            saves.Children.Add(Counter("Провалы",S.Failures,false));
            if (ClassAbilities2014.WardLimit(S,stats) is > 0 and var maxWard)
                saves.Children.Add(Text(S.Fields.ContainsKey(ClassAbilities2014.Ward) ?
                    $"Магическая защита · {S.Number(ClassAbilities2014.Ward)}/{maxWard}" :
                    "Магическая защита · создаётся заклинанием Ограждения 1-го круга или выше",14,true));
            if (Life2014.Dying(S))
            {
                if (ClassAbilities2014.Level(S,"Небожитель") >= 14 && S.Used.GetValueOrDefault("Жгучее возмездие")==0)
                    saves.Children.Add(Button("Жгучее возмездие",() => Commit(() =>
                    {
                        stats.ChangeHealth(stats.Maximum/2,false);
                        if (Auto.FeatUses) S.Used["Жгучее возмездие"]=1;
                    })));
                saves.Children.Add(Button("Спасбросок от смерти",() => D20("Спасбросок от смерти",stats.DeathSaveBonus,10,death:true),true));
                saves.Children.Add(Text("1 · два провала   10+ · успех   20 · 1 хит"));
                saves.Children.Add(Text(Auto.RiseAfterSaves ? "3 успеха · 1 хит (домашнее правило)" : "3 успеха · стабильность"));
            }
            else if (S.Current == 0) saves.Children.Add(Text(Life2014.Dead(S) ? "Герой погиб" : "Стабилен · 1 хит через 1к4 ч.",16,true));
            if (editor != null) return Box("Хиты",editor.HitPoints(),saves);
            return Box("Хиты", Text($"{S.Current} / {stats.Maximum}   + {S.Temporary} врем.", 21, true),
                FieldRow("*,2*", amount, type),critical,
                HeroRow(Button("Урон", () => Apply(n => stats.ChangeHealth(n, true, DamageTypes.Parse(type.SelectedItem as string),critical.IsChecked == true,Auto.Effects)), true),
                    Button("Лечение", () => Apply(n => stats.ChangeHealth(n, false))),
                    Button("Временные", () => Apply(n => S.Temporary = n))),
                Text($"Временная поправка максимума · {FormatModifier(S.Number("Поправка хитов"))}"),
                HeroRow(Button("+ к максимуму", () => Apply(n =>
                    S.Fields["Поправка хитов"] = ((int)Math.Min(int.MaxValue, (long)n + S.Number("Поправка хитов"))).ToString())),
                    Button("− от максимума", () => Apply(n => S.Fields["Поправка хитов"] =
                        (S.Number("Поправка хитов") - Math.Min(n, stats.Maximum-1)).ToString())),
                    Button("Сбросить поправку", () => Commit(() => S.Fields.Remove("Поправка хитов")),enabled:S.Number("Поправка хитов")!=0)),
                saves);
        }
    }
}
