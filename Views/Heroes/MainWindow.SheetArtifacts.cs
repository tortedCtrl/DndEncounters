using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void AddArtifactActions(StackPanel panel, Gear g, HomebrewMagicItem item)
        {
            if (g.ChargeSeconds.Count > 0)
                panel.Children.Add(Text("Осталось секунд · " + string.Join(", ",g.ChargeSeconds)));
            if (g.ChargeSeconds.Count > 0 || g.ArtifactResults.Values.Any(r => r.Rounds > 0))
            {
                var advance = HeroRow(Button("Прошёл раунд",() => Commit(() => ArtifactRules.Advance(S,g,6,true))));
                if (g.ChargeSeconds.Count > 0)
                    advance.Children.Add(Button("Прошла 1 секунда",() => Commit(() => ArtifactRules.Advance(S,g,1,false))));
                panel.Children.Add(advance);
            }
            foreach (var power in item.Powers)
            {
                if (power.Legendary)
                {
                    panel.Children.Add(Text(ArtifactRules.Caption(power) + " · доступно после броска характеристики"));
                    continue;
                }
                var last = g.ArtifactResults.GetValueOrDefault(power.Id);
                var action = Button(ArtifactRules.Caption(power),() =>
                {
                    string report = "";
                    Commit(() => report = ArtifactRules.Use(S,g,power,Auto),report:()=>report);
                },true,ArtifactRules.Available(S,g,power,Auto));
                panel.Children.Add(action);
                if (last == null) continue;
                panel.Children.Add(Text(last.Report));
                if (!last.Disabled && last.Index >= 0 && last.Index < power.Rows.Count)
                {
                    var row = power.Rows[last.Index];
                    if (row.Spell is {} spell) panel.Children.Add(w.ArtifactSpellLink(spell));
                    foreach (var (title,formula) in new[] { ("Начало хода",row.OnTurn), ("При атаке",row.OnAttack) })
                        if (formula.Length > 0)
                            panel.Children.Add(Button($"{title} · {formula}",()=>Notice(title+" · "+ArtifactRules.Trigger(formula))));
                }
                if (last.Rounds > 0) panel.Children.Add(Text($"Осталось раундов · {last.Rounds}",14,true));
                string finish = last.Disabled ? "Срок прошёл · включить" :
                    power.StopOnRepeat ? "Завершить действие и отключить" : "Завершить и убрать результат";
                panel.Children.Add(Button(finish,() => Commit(() => ArtifactRules.Finish(S,g,power))));
            }
        }
    }
}
