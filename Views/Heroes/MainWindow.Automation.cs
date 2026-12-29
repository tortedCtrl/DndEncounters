using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private StackPanel AutomationPanel()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(Heading("Автоматизация листа", "Действует для всех героев. Настройки сохраняются сразу. Расход ресурсов настраивается отдельно от изменения хитов и эффектов."));
        var status = EditorNote();
        void Option(string title, string example, Func<SheetAutomation, bool> read,
            Func<SheetAutomation, bool, SheetAutomation> change)
        {
            var check = new CheckBox { Content = title, IsChecked = read(_store.Automation) };
            check.IsCheckedChanged += (_, _) =>
            {
                bool on = check.IsChecked == true;
                if (on == read(_store.Automation)) return;
                try
                {
                    _store.Configure(_store.Theme, change(_store.Automation, on));
                    status.Text = "Сохранено";
                    _refreshSheet?.Invoke();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    check.IsChecked = !on;
                    status.Text = "Настройки не сохранены. " + ex.Message;
                }
            };
            panel.Children.Add(check);
            panel.Children.Add(new TextBlock { Text = example, TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("SummaryBrush") });
        }
        Option("Применять эффекты способностей и заклинаний", "Вкл. — лечение меняет хиты, заклинание отмечает концентрацию. Выкл. — результат для ручного учёта. Постоянные бонусы сохраняются.",
            a => a.Effects, (a, v) => a with { Effects = v });
        Option("Сравнивать бросок со сложностью", "Вкл. — 14 против СЛ 15 даёт провал, при провале проверки концентрации она снимается. Выкл. — показывается только бросок.",
            a => a.CheckResults, (a, v) => a with { CheckResults = v });
        Option("Всегда проходить проверки без броска · домашнее правило", "Вкл. — проверки навыков, характеристик и обычные спасброски успешны независимо от СЛ. Выкл. — бросается к20. На атаки, инициативу и спасброски от смерти не влияет.",
            a => a.AutomaticSuccess, (a, v) => a with { AutomaticSuccess = v });
        Option("Расходовать ячейки заклинаний", "Вкл. — списывается выбранная ячейка, в том числе магии договора. Выкл. — можно использовать даже исчерпанный круг и отмечать расход вручную.",
            a => a.SpellSlots, (a, v) => a with { SpellSlots = v });
        Option("Расходовать применения черт", "Вкл. — у «Везунчика» после применения останется 2 из 3. Выкл. — счётчики и ограничения до отдыха отслеживаете вы. Это касается и Костей Хитов для черт.",
            a => a.FeatUses, (a, v) => a with { FeatUses = v });
        Option("Расходовать заряды предметов", "Вкл. — «Лекарь» и заклинания предметов тратят заряды, использованное зелье исчезает из рюкзака. Выкл. — отмечайте их вручную в инвентаре.",
            a => a.ItemCharges, (a, v) => a with { ItemCharges = v });
        Option("Подъём после трёх успехов · домашнее правило", "Вкл. — герой получает 1 хит. Выкл. — по правилам 2014 герой стабилен при 0 хитов и приходит в себя через 1к4 часа или после лечения.",
            a => a.RiseAfterSaves, (a,v) => a with { RiseAfterSaves = v });
        panel.Children.Add(status);
        return panel;
    }
}
