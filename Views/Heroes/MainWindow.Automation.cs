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
        var resetOptions = new StackPanel { Spacing = 8, IsVisible = _store.Automation.RisingWildMagic };
        void Option(string title, string example, Func<SheetAutomation, bool> read,
            Func<SheetAutomation, bool, SheetAutomation> change, StackPanel? parent = null)
        {
            var check = new CheckBox { Content = title, IsChecked = read(_store.Automation) };
            check.IsCheckedChanged += (_, _) =>
            {
                bool on = check.IsChecked == true;
                if (on == read(_store.Automation)) return;
                try
                {
                    _store.Configure(_store.Theme, change(_store.Automation, on));
                    resetOptions.IsVisible = _store.Automation.RisingWildMagic;
                    status.Text = "Сохранено";
                    _refreshSheet?.Invoke();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    check.IsChecked = !on;
                    status.Text = "Настройки не сохранены. " + ex.Message;
                }
            };
            (parent ?? panel).Children.Add(check);
            (parent ?? panel).Children.Add(new TextBlock { Text = example, TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("SummaryBrush") });
        }
        Option("Спасброски от состояний · герои", "В начале хода, если задана характеристика и СЛ.",
            a => a.HeroConditionSaves, (a,v) => a with { HeroConditionSaves = v });
        Option("Спасброски от состояний · монстры", "В начале хода, если задана характеристика и СЛ.",
            a => a.MonsterConditionSaves, (a,v) => a with { MonsterConditionSaves = v });
        Option("Автоматический расчет урона в бою", "Броски урона и лечения изменяют хиты выбранных целей.",
            a => a.CombatDamage, (a,v) => a with { CombatDamage = v });
        Option("Применять эффекты способностей и заклинаний", "Вкл. — лечение меняет хиты, заклинание отмечает концентрацию. Выкл. — результат для ручного учёта. Постоянные бонусы сохраняются.",
            a => a.Effects, (a, v) => a with { Effects = v });
        Option("Сравнивать бросок со сложностью", "Вкл. — 14 против СЛ 15 даёт провал, при провале проверки концентрации она снимается. Выкл. — показывается только бросок.",
            a => a.CheckResults, (a, v) => a with { CheckResults = v });
        Option("Автоматически бросать на концентрацию", "После урона лист бросает к20 на спасбросок ТЕЛ и сравнивает результат со СЛ даже при включённом автоматическом успехе или отключённом сравнении. При провале концентрация снимается.",
            a => a.RollConcentration, (a, v) => a with { RollConcentration = v });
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
        Option("Дикая магия · проверять при расходе ячейки", "Для чародея Дикой магии каждое списание ячейки вызывает бросок к20. При выпадении 1 открывается результат к100.",
            a => a.WildMagic, (a,v) => a with { WildMagic = v });
        Option("Растущий шанс дикой магии · домашнее правило", "После каждого броска без волны порог растёт на 1. После волны порог снова равен 1.",
            a => a.RisingWildMagic, (a,v) => a with { RisingWildMagic = v,
                WildMagicEpoch = a.ResetWildMagic ? Guid.NewGuid() : a.WildMagicEpoch });
        Option("Сбрасывать счётчик при переключении правила", "При отключении и включении растущего шанса все герои начинают с порога 1. Снимите отметку, чтобы запоминать прогресс.",
            a => a.ResetWildMagic, (a,v) => a with { ResetWildMagic = v },resetOptions);
        panel.Children.Add(resetOptions);
        panel.Children.Add(status);
        return panel;
    }
}
