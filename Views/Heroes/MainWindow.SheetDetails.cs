using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static DndEncounters.SelfParameter;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private static string Genitive(string a) => a switch
        {
            "Сила" => "силы", "Ловкость" => "ловкости", "Телосложение" => "телосложения",
            "Интеллект" => "интеллекта", "Мудрость" => "мудрости", _ => "харизмы"
        };
        private static string Accusative(string a) => a switch
        {
            "Сила" => "силу", "Харизма" => "харизму", _ => a.ToLowerInvariant()
        };

        // Краткая памятка по Appendix A, Basic Rules 2014.
        internal static string Condition(string name) => name switch
        {
            "Ослепление" => "Проверки, требующие зрения, проваливаются. Атаки существа идут с помехой, атаки по нему — с преимуществом.",
            "Очарование" => "Нельзя атаковать очаровавшего и направлять на него вредные эффекты. Он получает преимущество на социальные проверки против вас.",
            "Глухота" => "Существо не слышит. Проверки, требующие слуха, автоматически проваливаются.",
            "Истощение" => "Эффекты накапливаются по степеням. 1 · Помеха на проверки. 2 · Половина скорости. 3 · Помеха на атаки и спасброски. 4 · Половина максимума хитов. 5 · Скорость 0. 6 · Смерть. После длительного отдыха с едой и водой снимите одну степень.",
            "Испуг" => "Пока источник страха виден, атаки и проверки идут с помехой. Нельзя добровольно приближаться к источнику.",
            "Захват" => "Скорость равна нулю, бонусы к ней не действуют. Захват заканчивается, если удерживающий недееспособен или цель оказалась за пределами его досягаемости.",
            "Недееспособность" => "Нельзя совершать действия, бонусные действия и реакции.",
            "Невидимость" => "Без особых чувств или магии вас не видно. Шум и следы могут выдать местоположение. Атаки по вам идут с помехой, ваши — с преимуществом.",
            "Паралич" => "Недееспособность, нельзя двигаться или говорить. Спасброски СИЛ и ЛОВ проваливаются. Атаки по цели с преимуществом, попадания с расстояния до 5 футов критические.",
            "Окаменение" => "Тело превращено в камень. Недееспособность, нет восприятия окружения, движения и речи. Атаки по цели с преимуществом. Провал спасбросков СИЛ и ЛОВ, сопротивление всему урону, иммунитет к ядам и болезням.",
            "Отравление" => "Помеха на броски атаки и проверки характеристик.",
            "Сбит с ног" => "Можно ползти или потратить половину скорости, чтобы встать. Атаки существа с помехой. Атаки против него с преимуществом в пределах 5 футов и с помехой дальше.",
            "Опутан" => "Скорость 0, бонусы к ней не действуют. Против вас атакуют с преимуществом. Ваши атаки и спасброски ЛОВ идут с помехой.",
            "Ошеломление" => "Недееспособность, нельзя двигаться, речь затруднена. Провал спасбросков СИЛ и ЛОВ. Атаки по цели с преимуществом.",
            "Без сознания" => "Недееспособность, нет восприятия окружения, движения и речи. Существо падает и роняет предметы. Спасброски СИЛ и ЛОВ проваливаются. Атаки по цели с преимуществом, попадания в пределах 5 футов критические.",
            _ => "Описание состояния не задано."
        };

        private void Info(string title, string description) =>
            w.ShowSpellWindow(title, Stack(w.Heading(title, ""), w.CreateFormattedTextBlock(description)));

        private void ResourceHelp(ResourcePool pool)
        {
            string key = pool.Name == SpellRules2014.Points ? "Источник магии" : pool.Name;
            foreach (var c in S.Classes)
            {
                var found = ClassAbilities2014.Known(c).LastOrDefault(x => ClassActions2014.PoolName(x.Feature.Name) == key).Feature;
                if (found != null && key is not ("Божественный канал" or "Вдохновение барда" or "Источник магии"))
                {
                    ClassAction(c,found);
                    return;
                }
            }
            var features = S.Classes.SelectMany(c => Enumerable.Range(1,c.Level)
                .SelectMany(n => c.Article?.AtLevel(n) ?? []).Where(f => f.Name.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                .Select(f => $"{c.Name} · {f.Name}\n{f.Text}")).Distinct().ToList();
            var origin = new CharacterOrigin?[] { S.Race, S.Background }.Concat(S.Feats).OfType<CharacterOrigin>()
                .FirstOrDefault(o => pool.Name.StartsWith(o.Name) || o.Rules?.Resource == pool.Name);
            if (key == Life2014.Endurance) features.Add("Если урон опустил хиты до 0 и не убил вас сразу, вместо этого у вас остаётся 1 хит. При включённых эффектах срабатывает автоматически.");
            else if (key == Life2014.Chaos) features.Add("Получите преимущество на атаку, проверку или спасбросок. Если мастер вызвал волну дикой магии по этому умению, верните применение кнопкой +.");
            else if (origin != null)
            {
                string description = origin.DisplayDescription();
                int start = description.IndexOf(key, StringComparison.OrdinalIgnoreCase);
                features.Add(start < 0 ? description : description[start..].Split('\n')[0]);
            }
            if (key == "Божественный канал") features.Add("Выберите доступный эффект домена или клятвы. Способ применения указан в его описании. Потратьте одно применение.");
            if (features.Count == 0) features.Add("Используйте − для расхода и + для возврата. Условия применения этого ресурса задаёт мастер.");
            Info(pool.Name, string.Join("\n\n", features) + $"\n\nЗапас · {pool.Max}. Восстановление · " +
                (pool.ShortRest ? "короткий или длительный отдых." : "длительный отдых."));
        }

        private WrapPanel Status()
        {
            if (editor == null && w._sheetBattle is {} battle && battle.ActiveCombat.Heroes.Find(m => m.HeroId == hero.Id) is {} member)
            {
                var controls = w.ConditionButtons(battle,member);
                controls.Children.Add(Button(S.Concentrating ? "Завершить концентрацию" : "Концентрация", () => Commit(() =>
                {
                    if (S.Concentrating) stats.EndConcentration(); else S.Concentrating = true;
                }), S.Concentrating));
                return controls;
            }
            var row = HeroRow(Button("Выдать состояние", () =>
            {
                var panel = Stack();
                var selected = new HashSet<string>(S.Conditions);
                foreach (var name in CreatureChoices.Conditions)
                {
                    bool immune = stats.Effects.Any(e => e.Parameter == ConditionImmunity && e.Conditions.Contains(name));
                    var check = new CheckBox { Content = name + (immune ? " · иммунитет" : ""), IsChecked = selected.Contains(name),
                        IsEnabled = selected.Contains(name) || !immune };
                    check.IsCheckedChanged += (_, _) =>
                    {
                        if (check.IsChecked == true) selected.Add(name); else selected.Remove(name);
                    };
                    panel.Children.Add(check);
                }
                panel.Children.Add(w.ActionButton("Применить", () =>
                {
                    CloseDialog(panel);
                    Commit(() =>
                    {
                        foreach (var removed in S.Conditions.Except(selected)) S.ConditionEnds.Remove(removed);
                        S.Conditions = selected;
                    });
                }, true));
                w.ShowSpellWindow("Состояния", panel, modal: true);
            }), Button(S.Concentrating ? "Завершить концентрацию" : "Концентрация", () => Commit(() =>
                {
                    if (S.Concentrating) stats.EndConcentration(); else S.Concentrating = true;
                }), S.Concentrating));
            foreach (var name in S.Conditions)
                row.Children.Add(Button(name, () => Info(name, Condition(name)), true));
            row.HorizontalAlignment = HorizontalAlignment.Right;
            return row;
        }

    }
}
