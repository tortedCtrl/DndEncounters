using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void OpenFeat(HomebrewFeat feat, FeatAction[] actions)
        {
            if (editor != null) { Notice("Сохраните лист перед применением черты."); return; }
            var dialog = Stack();
            var controls = Stack();
            var result = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 16, LineHeight = 24 };
            var targets = w.SheetHeroes.Where(h => h.Sheet?.Edition == 2014).OrderByDescending(h => h.Id == hero.Id).ToArray();
            var target = w.Select(targets.Select((h, i) => $"{i+1}. {h.Name} · {h.Sheet!.Current ?? h.MaxHitPoints}/{h.MaxHitPoints} хитов"), "Цель");
            w.UseTargetPictures(target,targets);
            target.SelectedIndex = 0;
            var select = w.Select(actions.Select(x => x.Title), "Действие");
            select.SelectedIndex = 0;
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            bool applied = false;
            WildMagic2014.Check? wild = null;
            var use = new Button { Content = "Применить", Classes = { "primary" } };
            use.Click += (_, _) => Apply();
            void Update()
            {
                if (select.SelectedIndex < 0 || target.SelectedIndex < 0) return;
                var action = actions[select.SelectedIndex];
                target.IsVisible = action.Targeted;
                var sheet = action.Targeted ? targets[target.SelectedIndex].Sheet! : S;
                var reason = action.Blocked(S, sheet, Auto);
                use.IsEnabled = reason == null;
                use.IsVisible = action.Effect != FeatEffect.Reference;
                status.Text = action.Recharge(S, sheet) + (reason == null ? "" : "\n" + reason);
                if (action.Kit && reason == null) status.Text += Auto.ItemCharges ? "\nБудет потрачено одно применение комплекта целителя." : "\nКомплект учитывается вручную.";
                if (action.Slot > 0 && !Auto.SpellSlots) status.Text += "\nРасход ячеек вручную.";
                if (!Auto.Effects && use.IsVisible) status.Text += "\nПрименение эффектов вручную.";
                if (!Auto.FeatUses && (action.Pool != null || action.TargetLimit != null || action.HitDie != null)) status.Text += "\nРасход применений вручную.";
            }
            void Apply()
            {
                if (applied || select.SelectedIndex < 0 || target.SelectedIndex < 0) return;
                var action = actions[select.SelectedIndex];
                var actor = hero.CopyForEditing();
                var other = action.Targeted ? targets[target.SelectedIndex] : hero;
                var recipient = other.Id == hero.Id ? actor : other.CopyForEditing();
                try
                {
                    var outcome = action.Apply(feat, actor.Sheet!, recipient.Sheet!, Auto);
                    var check = action.Slot > 0 && Auto.SpellSlots ? WildMagic2014.Spend(actor.Sheet!,Auto) : null;
                    bool saveActor = outcome.ActorChanged || recipient == actor && outcome.TargetChanged;
                    bool saveTarget = recipient != actor && outcome.TargetChanged;
                    if (saveTarget) new HeroStats(recipient.Sheet!).Sync(recipient);
                    if (saveActor)
                    {
                        new HeroStats(actor.Sheet!).Sync(actor);
                        if (!w.SaveSheet(actor)) { result.Text = w._status?.Text; return; }
                    }
                    if (saveTarget && !w.SaveSheet(recipient))
                    {
                        result.Text = w._status?.Text ?? "Изменения цели не сохранены.";
                        if (saveActor)
                        {
                            var restore = hero.CopyForEditing();
                            restore.Sheet!.Revision = actor.Sheet!.Revision;
                            if (!w.SaveSheet(restore)) result.Text += "\nНе удалось вернуть расход. Проверьте инвентарь и применения.";
                        }
                        use.IsEnabled = false;
                        return;
                    }
                    wild = check;
                    applied = true;
                    controls.IsVisible = false;
                    result.Text = (action.Targeted ? $"Цель · {recipient.Name}\n" : "") + outcome.Report;
                }
                catch (ArgumentException ex) { result.Text = ex.Message; }
            }
            select.SelectionChanged += (_, _) => Update();
            target.SelectionChanged += (_, _) => Update();
            controls.Children.Add(actions.Length > 1 ? select : new TextBlock { Text = actions[0].Title, TextWrapping = TextWrapping.Wrap });
            controls.Children.Add(target);
            controls.Children.Add(status);
            controls.Children.Add(use);
            Update();
            dialog.Children.Add(controls);
            dialog.Children.Add(result);
            dialog.Children.Add(w.OriginDescription(feat));
            w.ShowSpellWindow(feat.Name, dialog, closed: () =>
            {
                var current = w.SheetHeroes.FirstOrDefault(x => x.Id == hero.Id);
                if (current == null || current.Sheet?.Revision == S.Revision) return;
                var offset = w._pageScroll?.Offset ?? default;
                var view = new SheetView(w,current.CopyForEditing(),tab);
                view.Render(false);
                if (wild != null) view.ShowWildMagic(wild);
                var scroll = w._pageScroll;
                Dispatcher.UIThread.Post(() => { if (scroll != null) scroll.Offset = offset; }, DispatcherPriority.Loaded);
            });
        }
    }
}
