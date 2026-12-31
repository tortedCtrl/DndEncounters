using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    // Листы хранятся отдельно. При ошибке записи возвращаем уже записанные версии.
    private string? SaveHealing(IReadOnlyCollection<Hero> changes)
    {
        var originals = SheetHeroes.Where(h => changes.Any(x => x.Id == h.Id)).ToDictionary(h => h.Id);
        if (changes.Any(h => !originals.TryGetValue(h.Id,out var old) || old.Sheet?.Revision != h.Sheet!.Revision))
            return "Один из листов изменился. Откройте действие заново.";
        foreach (var h in changes) new HeroStats(h.Sheet!).Sync(h);
        var saved = new Stack<Hero>();
        foreach (var h in changes)
        {
            if (SaveSheet(h)) { saved.Push(h); continue; }
            var failed = new List<string>();
            foreach (var changed in saved)
            {
                var old = originals[changed.Id].CopyForEditing();
                old.Sheet!.Revision = changed.Sheet!.Revision;
                if (!SaveSheet(old)) failed.Add(old.Name);
            }
            return failed.Count > 0 ? "Не удалось отменить лечение. Проверьте листы " + string.Join(", ",failed) :
                "Лечение не сохранено. Проверьте доступность папки сохранений.";
        }
        return null;
    }

    private sealed partial class SheetView
    {
        private void DistributeLife(StackPanel panel,int level,ResourcePool pool)
        {
            if (editor != null) { Notice("Сохраните лист перед лечением других героев."); return; }
            int budget = level*5;
            int left = pool.Max-S.Used.GetValueOrDefault(pool.Name);
            var prompt = Text("",16,true);
            var error = Text("");
            var selected = new Dictionary<Guid,int>();
            var targets = w.SheetHeroes.Where(h => h.Sheet?.Edition == 2014 && ClassActions2014.LifeLimit(h.Sheet)>0).ToList();
            panel.Children.Add(Text($"Божественный канал · {left}/{pool.Max} · восстановление после короткого или длительного отдыха"));
            panel.Children.Add(Text("Выберите листы героев в пределах 30 футов. Дистанцию проверяет игрок."));
            panel.Children.Add(prompt);
            var controls = Stack();
            var apply = Button(Auto.Effects ? "Применить к выбранным листам" : "Рассчитать лечение вручную",() =>
            {
                var copies = targets.Where(t => selected.ContainsKey(t.Id)).ToDictionary(h => h.Id,h => h.CopyForEditing());
                var actor = hero.CopyForEditing();
                copies[hero.Id] = actor;
                try
                {
                    ClassActions2014.PreserveLife(actor.Sheet!,selected.ToDictionary(x => copies[x.Key].Sheet!,x => x.Value),Auto);
                    string message = string.Join(" · ",selected.Select(x => $"{copies[x.Key].Name} +{x.Value}"));
                    if (!Auto.Effects) copies.Clear();
                    if (Auto.FeatUses) copies[hero.Id] = actor;
                    else if (!selected.ContainsKey(hero.Id)) copies.Remove(hero.Id);
                    var failure = w.SaveHealing(copies.Values);
                    CloseDialog(panel);
                    Redraw(w.SheetHeroes.Single(h => h.Id == hero.Id));
                    Notice(failure ?? message);
                }
                catch (ArgumentException ex) { error.Text = ex.Message; }
            },true);
            var fields = new CollectionFields<Hero>(targets,h => h.Name);
            fields.Number("Хиты",h => h.Sheet!.Current ?? 0,"По хитам");
            w.AddCollection(controls,fields,new(),(h,_) =>
            {
                int limit = ClassActions2014.LifeLimit(h.Sheet!);
                var value = Text(selected.GetValueOrDefault(h.Id).ToString());
                void Set(int n)
                {
                    int available = budget-selected.Values.Sum()+selected.GetValueOrDefault(h.Id);
                    int count = Math.Clamp(n,0,Math.Min(limit,available));
                    if (count == 0) selected.Remove(h.Id); else selected[h.Id]=count;
                    value.Text = count.ToString();
                    Remaining();
                }
                return HeroRow(Text($"{h.Name} · {h.Sheet!.Current}/{h.MaxHitPoints} · до +{limit}"),
                    Button("−",()=>Set(selected.GetValueOrDefault(h.Id)-1)),value,
                    Button("+",()=>Set(selected.GetValueOrDefault(h.Id)+1)),Button("До половины",()=>Set(limit)),Button("Сбросить",()=>Set(0)));
            },()=>Text("Нет раненых героев с менее чем половиной хитов."));
            panel.Children.Add(controls);
            panel.Children.Add(error);
            panel.Children.Add(apply);
            void Remaining()
            {
                prompt.Text = $"Осталось распределить · {budget-selected.Values.Sum()} из {budget}";
                apply.IsEnabled = selected.Count>0 && (left>0 || !Auto.FeatUses);
            }
            Remaining();
        }
    }
}
