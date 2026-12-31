using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void D20(string label,int bonus,int? target = null,bool advantage = false,bool concentration = false,
            bool initiative = false,Loadout2014.Strike? attack = null,bool death = false,int? automaticCheck = null,string? ability = null, bool asked = false)
        {
            bool compare = automaticCheck.HasValue || Auto.CheckResults;
            bool saving = death || concentration || label.StartsWith("Спасбросок");
            if (concentration) ability = "Телосложение";
            var panel = Stack();
            var used = new HashSet<string>();
            int RollDie()
            {
                int n = Random.Shared.Next(1,21);
                if (n == 1 && S.Race is { Edition:2014, Name:"Полурослик" }) n = Random.Shared.Next(1,21);
                return n;
            }
            if (initiative && ClassAbilities2014.Level(S,"Варвар") >= 7) advantage = true;
            bool Critical(int value) => value >= (attack?.CriticalAt ?? 20);
            if (saving && ability == "Ловкость" && S.Active.Any(p => p.BookId == 100)) advantage = true;
            if (saving && (death || ability == "Мудрость") && S.Active.Any(p => p.BookId == 158)) advantage = true;
            if (saving && (ability is "Интеллект" or "Мудрость" or "Харизма") && S.Active.Any(p => p.BookId == 3049)) advantage = true;
            if (S.Active.Any(p => p.BookId == 264 || saving && p.BookId == 6)) advantage = true;
            if (!asked && S.Inspired && !advantage && automaticCheck == null && editor == null)
            {
                _ = AskInspiration();
                return;
            }
            async System.Threading.Tasks.Task AskInspiration()
            {
                var revisionBefore = S.Revision;
                var dialog = new AppDialog { Title = "Вдохновение", Width = 380, Height = 250,
                    Background = w.ThemeBrush("WindowBrush"), Foreground = w.ThemeBrush("TextBrush") };
                var choices = Stack(Text(label), Button("Бросить обычно", () => dialog.Close(1)),
                    Button("Потратить вдохновение", () => dialog.Close(2), true),
                    Button("Отмена", dialog.Close));
                choices.Margin = new Avalonia.Thickness(16);
                dialog.Content = new ScrollViewer { Content = choices };
                var answer = await dialog.ShowDialog<int>(w);
                if (answer is not (1 or 2)) return;
                if (w.SheetHeroes.FirstOrDefault(x => x.Id == hero.Id)?.Sheet?.Revision != revisionBefore)
                {
                    Notice("Лист изменился. Повторите бросок.");
                    return;
                }
                if (answer == 2)
                {
                    Commit(() => S.Inspired = false);
                    if (w.SheetHeroes.FirstOrDefault(x => x.Id == hero.Id)?.Sheet?.Inspired != false) return;
                }
                D20(label,bonus,target,answer == 2,concentration,initiative,attack,death,automaticCheck,ability,true);
            }
            int die = RollDie();
            string dice = die.ToString();
            if (advantage)
            {
                int second = RollDie();
                dice += $" и {second} → {Math.Max(die,second)}";
                die = Math.Max(die,second);
            }
            if ((saving || attack != null || label.StartsWith("Атака")) && S.Active.Any(p => p.BookId == 9))
            {
                int bless = Random.Shared.Next(1, 5);
                bonus += bless;
                dice += $" (Благословение +{bless} учтено)";
            }
            if (initiative && S.Active.Any(p => p.BookId == 2442))
            {
                int extra = Random.Shared.Next(1,9);
                bonus += extra;
                dice += $" (Дар готовности +{extra} учтено)";
            }
            var damage = attack?.Roll(Critical(die));
            if (initiative && Auto.FeatUses && FeatActions2014.InitiativePool(S) is { } key && S.Used.GetValueOrDefault(key) > 0)
                Commit(() => S.Used.Remove(key),key + " снова доступен");
            if (initiative && Auto.FeatUses)
            {
                var gains = ClassAbilities2014.OnInitiative(S);
                if (gains.Count > 0) Commit(() =>
                {
                    foreach (var (name,n) in gains) S.Used[name] -= n;
                },string.Join(" · ",gains.Select(g => $"{g.Key} +{g.Value}")));
            }
            Action? pending = null;
            var revision = S.Revision;
            bool Current()
            {
                if (w._pageScroll?.Content == page && !w._editingSheet &&
                    w._heroes.Find(h => h.Id == hero.Id)?.Sheet?.Revision == revision) return true;
                panel.Children.Clear();
                panel.Children.Add(Text("Лист изменился. Повторите бросок с листа."));
                return false;
            }
            void Present()
            {
                panel.Children.Clear();
                var result = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 17 };
                result.Inlines!.Add(new Run(label + " · " + dice + " "));
                result.Inlines.Add(new Run($"{(bonus < 0 ? "−" : "+")} {Math.Abs((long)bonus)}")
                    { Foreground = w.ThemeBrush("TempHpBrush"), FontWeight = FontWeight.Bold });
                int minimum = label.Contains("Убеждение (") || label.Contains("Обман (") ?
                    ClassAbilities2014.Level(S,"Коллегия красноречия") >= 3 ? 10 : 1 : 1;
                if (ClassAbilities2014.Level(S,"Плут") >= 11 && MonsterRules.SkillAbilities.Keys.Any(k =>
                    label.Contains(k + " (") && stats.Trained(k))) minimum = 10;
                if (die < minimum) result.Inlines.Add(new Run($" (к20 → {minimum})"));
                result.Inlines.Add(new Run($" = {Math.Max(minimum,die) + bonus}") { FontWeight = FontWeight.Bold });
                bool passed = death && die == 20 || !(death && die == 1) && Math.Max(minimum,die) + bonus >= target;
                if (target.HasValue && compare) result.Inlines.Add(new Run($" · СЛ {target} · " + (passed ? "Успех" : "Провал")));
                panel.Children.Add(result);
                bool legendary = false;
                if (!passed && ability != null)
                foreach (var g in S.Gear)
                foreach (var power in g.Magic?.Powers ?? [])
                {
                    if (power.Mode != (saving ? ArtifactMode.LegendarySave : ArtifactMode.LegendaryCheck) ||
                        power.Ability != "Все" && power.Ability != ability || !ArtifactRules.Available(S,g,power,Auto)) continue;
                    legendary = true;
                    panel.Children.Add(Button($"{g.Item.Name} · {power.Name} · заменить провал успехом (−{power.Cost})",() =>
                    {
                        if (!Current()) return;
                        pending = null;
                        string report = "";
                        Commit(() =>
                        {
                            report = ArtifactRules.Use(S,g,power,Auto,targetCondition:w._sheetBattle == null ? null : QueueCondition);
                            if (concentration) S.Checks.RemoveAt(automaticCheck ?? 0);
                        });
                        panel.Children.Clear();
                        panel.Children.Add(Text(report,16,true));
                    }));
                }
                if (attack != null && damage is {} dmg)
                {
                    if (die == 1) panel.Children.Add(Text("Промах · натуральная 1"));
                    else panel.Children.Add(Text((Critical(die) ? "Критический удар · " : "") +
                        (attack.Damage == null ? dmg.Formula : $"Урон · {dmg.Formula} = {dmg.Total}"),17,true));
                }
                var rerolls = Life2014.Rerolls(S,saving,attack != null).Where(p => !used.Contains(p.Name) &&
                    !(p.Name == Life2014.Chaos && advantage) && !(p.Name is "Упорный" or "Ци" or "Любимчик богов" or SpellRules2014.Points && passed)).ToList();
                foreach (var p in rerolls)
                {
                    int left = p.Max - S.Used.GetValueOrDefault(p.Name);
                    string name = p.Name switch
                    {
                        "Ци" => "Алмазная душа · Ци",
                        SpellRules2014.Points => "Волшебное указание",
                        "Удача темнейшего" => "Удача темнейшего · +1к10",
                        "Любимчик богов" => "Любимчик богов · +2к4",
                        _ => p.Name
                    };
                    panel.Children.Add(Button($"{name} · {left}/{p.Max}", () =>
                    {
                        if (!Current()) return;
                        used.Add(p.Name);
                        if (Auto.FeatUses)
                        {
                            Commit(() => S.Used[p.Name] = p.Max-left+1);
                            revision = S.Revision;
                        }
                        if (p.Name is "Любимчик богов" or "Удача темнейшего")
                        {
                            int extra = p.Name == "Удача темнейшего" ? Random.Shared.Next(1,11) : Random.Shared.Next(1,5)+Random.Shared.Next(1,5);
                            bonus += extra;
                            dice += $" ({p.Name} +{extra} в сумме бонусов)";
                            Present();
                            return;
                        }
                        int other = RollDie();
                        int previous = die;
                        void Choose(int n)
                        {
                            if (!Current()) return;
                            die = n;
                            dice = $"{previous} и {other} → {n}";
                            if ((Critical(die)) != (Critical(previous))) damage = attack?.Roll(Critical(die));
                            Present();
                        }
                        if (p.Name != "Везунчик") Choose(p.Name == Life2014.Chaos ? Math.Max(other,previous) : other);
                        else
                        {
                            panel.Children.Clear();
                            panel.Children.Add(Text("Везунчик · выберите к20"));
                            panel.Children.Add(HeroRow(Button($"Оставить {previous}",() => Choose(previous)),
                                Button($"Взять {other}",() => Choose(other),true)));
                        }
                    }));
                }
                if (!death && !(concentration && compare)) return;
                void Resolve()
                {
                    if (!Current()) return;
                    panel.Children.Clear();
                    pending = null;
                    panel.Children.Add(result);
                    string note = "";
                    Commit(() =>
                    {
                        if (death) note = Life2014.Save(S,die,Auto.RiseAfterSaves,bonus);
                        else if (passed) S.Checks.RemoveAt(automaticCheck ?? 0);
                        else stats.EndConcentration();
                    });
                    if (death) panel.Children.Add(Text(note,16,true));
                }
                if (rerolls.Count == 0 && !legendary) Resolve();
                else
                {
                    pending = Resolve;
                    panel.Children.Add(Button("Применить результат",Resolve,true));
                    panel.Children.Add(Text("После закрытия уведомления результат применится автоматически.",12));
                }
            }
            Present();
            w.ShowToast(panel,() => pending?.Invoke());
        }
    }
}
