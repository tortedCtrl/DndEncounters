using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void AddLibraryActions(StackPanel panel, Gear gear, HomebrewMagicItem item, bool available)
        {
            if (item.Consumable)
                panel.Children.Add(Button(Auto.ItemCharges ? "Использовать · −1" : "Использовать · расход вручную", () =>
                {
                    string report = "";
                    Commit(() => report = MagicItems2014.Consume(S,gear,Auto),report:()=>report);
                },true,available));
            if (item.Recovery != null && gear.Used > 0)
                panel.Children.Add(Button("Восстановить заряды по описанию", () =>
                {
                    int restored = 0;
                    Commit(() => restored = MagicItems2014.Recover(gear),report:()=> $"Восстановлено зарядов · {restored}");
                }));
            if (MagicItems2014.IsRing(gear)) return;
            var lines = item.Description.ReplaceLineEndings("\n").Split('\n');
            var tools = new StackPanel { Spacing = 6 };
            foreach (var id in item.References)
                if (SpellBook2014.ByNumber.TryGetValue(id,out var spell))
                    tools.Children.Add(w.SpellLink(new MonsterSpell(spell.Id,spell.Name,spell.Level),""));
            foreach (var r in item.Rules)
            {
                if (r.Line < 0 || r.Line >= lines.Length || r.Trigger == "Table") continue;
                var line = lines[r.Line];
                if (r.Rolls is not { Length: > 0 } && r.Difficulty == null && r.Cost == null) continue;
                var details = new StackPanel { Spacing = 4 };
                details.Children.Add(SheetDescription(line));
                foreach (var amount in r.Rolls ?? [])
                    details.Children.Add(Button($"Бросить {SelfEffects.AmountText(amount)}",() =>
                    {
                        var result = HeroStats.Roll(amount);
                        Notice($"{item.Name} · {SelfEffects.AmountText(amount)} = {result}");
                    }));
                if (r.Save != null && r.Difficulty is int dc)
                    details.Children.Add(Button($"Мой спасбросок · {r.Save} · СЛ {dc}",
                        ()=>D20($"Спасбросок · {r.Save}",stats.Saving(r.Save),dc,ability:r.Save)));
                if (r.Cost is > 0 && item.MaxCharges >= r.Cost && !item.Consumable)
                    details.Children.Add(Button($"Потратить зарядов · {r.Cost}",
                        ()=>Commit(()=>ArtifactRules.Spend(gear,r.Cost.Value),line),
                        enabled:available && gear.Used+r.Cost <= item.MaxCharges));
                var title = line.Replace("*","");
                tools.Children.Add(w.Collapsible(title.Length>58 ? title[..58]+"…" : title,details,false));
            }
            if (tools.Children.Count > 0) panel.Children.Add(w.Collapsible("Действия по описанию",tools,false));
        }

        private Avalonia.Controls.Button PowerButton(Gear g, ArtifactPower power) =>
            Button(ArtifactRules.Caption(power),() =>
            {
                string report = "";
                Commit(() => report = ArtifactRules.Use(S,g,power,Auto,targetCondition:w._sheetBattle == null ? null : QueueCondition),report:()=>report);
            },true,ArtifactRules.Available(S,g,power,Auto));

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
                var action = PowerButton(g,power);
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
