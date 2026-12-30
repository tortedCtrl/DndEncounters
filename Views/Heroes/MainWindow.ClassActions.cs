using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void ClassAction(HeroClass c,ClassFeature feature,string? group = null)
        {
            var name = ClassAbilities2014.Label(feature.Name);
            var key = group is "Боевое превосходство" or "Магический выстрел" or Progression2014.Technique
                ? group : ClassActions2014.PoolName(name);
            var pool = HeroRules2014.Pools(S,stats).Find(p => p.Name == key);
            var panel = Stack(Text(name,21,true),Text($"{c.Name} · {c.Subclass}"),w.CreateFormattedTextBlock(feature.Text));
            var revision = S.Revision;
            void Apply(Func<string> action)
            {
                if (w._pageScroll?.Content != page || w._heroes.FirstOrDefault(h => h.Id == hero.Id)?.Sheet?.Revision != revision)
                {
                    panel.Children.Add(Text("Лист изменился или закрыт. Откройте умение заново."));
                    return;
                }
                CloseDialog(panel);
                string report = "";
                Commit(() => report = action(),report: () => report);
            }
            if (name == "Ярость" && c.Level == 20 && c.Name == "Варвар" && c.Custom == null)
            {
                bool active = S.Get("Активно/Ярость") == "1";
                panel.Children.Add(Button(active ? "Завершить ярость" : "Войти в ярость · без ограничений",() => Apply(() =>
                {
                    S.Fields["Активно/Ярость"] = active ? "0" : "1";
                    return active ? "Ярость завершена" : "Ярость";
                }),true));
            }
            if (group == Progression2014.Fighting && name is "Перехват" or "Защита")
            {
                bool shield = S.Gear.Any(g => g.Worn && Loadout2014.Shield(g));
                bool weapon = S.Gear.Any(g => g.Held && Loadout2014.Weapon(g));
                var reaction = Text("",17,true);
                panel.Children.Add(Button(name == "Перехват" ? "Уменьшить урон союзнику" : "Создать помеху атакующему",() =>
                {
                    reaction.Text = name == "Перехват" ? $"Вычтите из урона до {Random.Shared.Next(1,11)+stats.Mastery} (1к10 + {stats.Mastery})" :
                        "Цель под защитой · противник совершает атаку с помехой";
                },true,shield || name == "Перехват" && weapon));
                panel.Children.Add(reaction);
            }
            if (group is "Боевое превосходство" or Progression2014.Technique)
                panel.Children.Add(Text($"СЛ манёвра · {8+stats.Mastery+Math.Max(stats.Mod("Сила"),stats.Mod("Ловкость"))} (лучшее из СИЛ и ЛОВ)"));
            if (c.Subclass == "Домен жизни" && name.Equals("Божественный канал: сохранение жизни",StringComparison.OrdinalIgnoreCase) && pool != null)
                DistributeLife(panel,c.Level,pool);
            else if (pool != null)
            {
                int left = pool.Max-S.Used.GetValueOrDefault(pool.Name);
                bool active = ClassActions2014.Toggle(pool.Name) && S.Get("Активно/"+pool.Name) == "1";
                panel.Children.Add(Text($"Осталось {left}/{pool.Max} · " + (pool.ShortRest ? "короткий или длительный отдых" : "длительный отдых")));
                var cost = w.Input("Расход","1");
                if (key is "Наложение рук" or "Лечащий свет" or "Утешение летнего двора")
                    panel.Children.Add(w.Field(key == "Наложение рук" ? "Сколько хитов восстановить себе" : "Кости лечения на себя",cost));
                string label = active ? "Завершить" : key switch
                {
                    "Второе дыхание" or "Исцеление тела" or "Наложение рук" or "Нерушимая жизнь" or "Лечащий свет"
                        or "Утешение летнего двора" or "Неземное восстановление" => "Лечить себя",
                    "Ярость" or "Песнь клинка" or "Ужасающий облик" or "Боевой дух" or "Мистический мастер" => "Применить",
                    "Боевое превосходство" or Progression2014.Technique => "Потратить и бросить кость превосходства",
                    _ => "Отметить применение"
                };
                panel.Children.Add(Button(label,() => Apply(() => ClassActions2014.Use(S,pool,Auto,
                    int.TryParse(cost.Text,out int n) ? n : 0)),true,active || left>0 || !Auto.FeatUses));
            }
            if (name == "Божественная кара")
            {
                var undead = new CheckBox { Content = "Нежить или исчадие" };
                var critical = new CheckBox { Content = "Критическое попадание" };
                panel.Children.Add(HeroRow(undead,critical));
                var slots = HeroRow();
                foreach (bool pact in new[] {false,true})
                    for (int i=0;i<9;i++)
                    {
                        int rank = i+1;
                        int left = HeroRules2014.Slots(S,pact)[i] - (Auto.SpellSlots ? (pact ? S.UsedPact : S.UsedSlots)[i] : 0);
                        if (left > 0) slots.Children.Add(Button($"{(pact ? "Договор" : "Ячейка")} {rank}",() =>
                            Apply(() => $"Кара · излучение {ClassActions2014.Smite(S,rank,pact,undead.IsChecked == true,critical.IsChecked == true,Auto)}")));
                    }
                panel.Children.Add(slots.Children.Count > 0 ? slots : Text("Нет доступных ячеек."));
            }
            var dice = ClassActions2014.Dice(feature.Text).Distinct().ToList();
            if (name == "Скрытая атака") dice = [((c.Level+1)/2,6)];
            if (name == "Божественный удар") dice = [(c.Level >= 14 ? 2 : 1,8)];
            var result = Text("",17,true);
            if (dice.Count > 0)
            {
                panel.Children.Add(Text("Броски из описания · расход отслеживается отдельно"));
                panel.Children.Add(HeroRow(dice.Select(d => Button($"{d.Count}к{d.Sides}",() =>
                {
                    int n = Enumerable.Range(0,d.Count).Sum(_ => Random.Shared.Next(1,d.Sides+1));
                    result.Text = $"{d.Count}к{d.Sides} = {n}";
                })).ToArray()));
                panel.Children.Add(result);
            }
            w.ShowSpellWindow(name,panel);
        }
    }
}
