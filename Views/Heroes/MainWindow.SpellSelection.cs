using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static DndEncounters.SpellRules2014;

namespace DndEncounters;

public partial class MainWindow
{
    private Button SpellLink(HomebrewSpell spell)
    {
        var link = ActionButton(spell.Name, () =>
        {
            var (summary, text) = SpellContent(spell);
            var body = new StackPanel { Spacing = 10, Children = { summary,text } };
            AddBattleSpell(body,spell,_sheetBattle?.ActiveCombat.Heroes.Find(m => m.HeroId == _shownHero));
            ShowSpellWindow(spell.Name,body,modal:_sheetBattle != null);
        });
        link.Content = new TextBlock { Text = spell.Name, TextWrapping = TextWrapping.Wrap, TextDecorations = TextDecorations.Underline };
        link.HorizontalAlignment = HorizontalAlignment.Stretch;
        link.HorizontalContentAlignment = HorizontalAlignment.Left;
        return link;
    }

    private void SpellSelection(StackPanel page, CharacterSheet s, CharacterSheet? original, bool rest, Action changed)
    {
        var stats = new HeroStats(s);
        var refresh = new List<Action>();
        void Changed()
        {
            foreach (var update in refresh) update();
            changed();
        }
        foreach (var c in s.Classes.Where(c => CanCast(c) && (!rest || Prepares(c))))
        {
            var prior = original?.Classes.Find(p => p.Name == c.Name);
            bool initial = prior == null;
            bool canPrepare = rest || initial || prior != null && Rank(prior) == 0;
            var panel = new StackPanel { Spacing = 6 };
            var summary = EditorNote();
            var selected = new StackPanel { Spacing = 4 };
            var pool = new StackPanel { Spacing = 5 };
            panel.Children.Add(summary);
            panel.Children.Add(selected);
            if (Prepares(c)) panel.Children.Add(Card(FreeList(c) ? "Список класса доступен целиком" : "Подготовка из книги",
                "Подготовку можно менять после длительного отдыха. Дополнительные заклинания подкласса не занимают места."));
            else panel.Children.Add(Card("Известные заклинания", "При получении уровня этого класса можно заменить одно изученное заклинание 1-го круга или выше."));
            if (c.Magic == ClassMagic.Third && c.Custom == null)
                panel.Children.Add(Card(c.Name == "Плут" ? "Иллюзия и Очарование" : "Воплощение и Ограждение",
                    $"Помимо заговоров можно выбрать заклинания других школ · до {OpenSchools(c)}."));
            foreach (var name in Granted(s,c).Distinct())
            {
                var spell = s.Spells.Find(sp => sp.Name.Split('[')[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
                panel.Children.Add(spell == null
                    ? new TextBlock { Text = $"✦ {name} · {c.Subclass} · нет полной карточки", TextWrapping = TextWrapping.Wrap }
                    : HeroRow(SpellLink(spell), new TextBlock { Text = $"{c.Subclass} · доступно всегда" }));
            }
            panel.Children.Add(pool);
            var buttons = new List<(HomebrewSpell Spell,Button Add)>();
            void Update()
            {
                selected.Children.Clear();
                summary.Text = Summary(s,c,stats);
                var chosen = Chosen(s,c);
                var replaced = prior == null ? [] : Chosen(original!, prior).Where(x => !s.Spells.Any(y => y.Id == x.Id)).ToList();
                foreach (var sp in chosen.OrderBy(x => x.Level).ThenBy(x => x.Name))
                {
                    bool prepared = s.Prepared.Contains(sp.Id);
                    var buttonsRow = new WrapPanel { ItemSpacing = 6 };
                    if (sp.Level > 0 && Prepares(c))
                    {
                        var toggle = ActionButton(prepared ? "✓ Подготовлено" : "Подготовить", () =>
                        {
                            if (prepared) s.Prepared.Remove(sp.Id); else s.Prepared.Add(sp.Id);
                            if (prepared && FreeList(c)) Forget(s,sp);
                            Changed();
                        });
                        toggle.IsEnabled = canPrepare && (prepared || CanPrepare(s,c,stats)) ||
                            prepared && chosen.Count(x => x.Level > 0 && s.Prepared.Contains(x.Id)) > PreparedLimit(c,stats);
                        buttonsRow.Children.Add(toggle);
                    }
                    bool wasKnown = original?.Spells.Any(x => x.Id == sp.Id) == true;
                    bool canReplace = prior != null && c.Level - prior.Level > replaced.Count(x => (x.Level == 0) == (sp.Level == 0)) &&
                        (sp.Level == 0 ? c.Name == "Изобретатель" : !Prepares(c));
                    if (!rest && (!wasKnown || canReplace))
                        buttonsRow.Children.Add(ActionButton("×", () => { Forget(s,sp); Changed(); }));
                    selected.Children.Add(FieldRow("70,*,Auto", new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = sp.Level == 0 ? "Заговор" : $"{sp.Level} круг" }, SpellLink(sp), buttonsRow));
                }
                foreach (var (spell,add) in buttons)
                {
                    bool picked = s.Spells.Any(x => x.Id == spell.Id);
                    add.Content = picked ? "✓" : "+";
                    add.IsEnabled = !picked && CanLearn(s,c,spell) && (!FreeList(c) || spell.Level == 0 || canPrepare && CanPrepare(s,c,stats));
                }
            }
            if (!rest || FreeList(c))
            {
                var options = _library.AllSpells.Where(sp => Eligible(s,sp).Contains(c) && (!rest || sp.Level > 0)).ToList();
                AddCollection(pool, SpellFields(options), new(), (sp,_) =>
                {
                    var add = ActionButton("+", () =>
                    {
                        if (!CanLearn(s,c,sp)) return;
                        Learn(s,c,sp);
                        if (FreeList(c) && sp.Level > 0) s.Prepared.Add(sp.Id);
                        Changed();
                    }, true);
                    add.IsEnabled = CanLearn(s,c,sp) && (!FreeList(c) || sp.Level == 0 || canPrepare && CanPrepare(s,c,stats));
                    buttons.RemoveAll(pair => pair.Spell.Id == sp.Id);
                    buttons.Add((sp,add));
                    return FieldRow("65,2*,2*,Auto", new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = sp.Level == 0 ? "Заговор" : $"{sp.Level} круг" },
                        SpellLink(sp), new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = sp.Classes, TextWrapping = TextWrapping.Wrap }, add);
                }, () => Card("Нет подходящих заклинаний", "Для карточки укажите класс или подкласс и доступный круг."), maxListHeight: 610);
            }
            refresh.Add(Update);
            Update();
            page.Children.Add(CardWithContent(panel));
        }
    }

    private sealed partial class Wizard
    {
        private void Magic()
        {
            foreach (var (key, _, _) in OriginRules2014.Magic(S)) Note(key);
            foreach (var c in S.Classes)
            {
                if (c.Subclass == "Круг земли")
                    Row(w.Field("Местность круга", Choice(["Болото","Гора","Лес","Луг","Побережье","Подземье","Пустыня","Тундра"],
                        S.Get("Местность круга"), v => S.Fields["Местность круга"] = v)));
                if (c.Subclass == "Божественная душа")
                    Row(w.Field("Склонность", Choice(["Добро","Зло","Закон","Хаос","Нейтралитет"], S.Get("Склонность"), v => S.Fields["Склонность"] = v)));
            }
            if (!S.Classes.Any(CanCast)) Note("Ваш класс пока не может накладывать заклинания.");
            w.SpellSelection(page,S,Original?.Sheet,false, () => Save());
            foreach (var sp in S.Spells.Where(x => Owner(S,x) == null && !Automatic(S,x)))
                Row(Btn($"{sp.Name} · без класса ×", () => { Forget(S,sp); Refresh(); }));
            page.Children.Add(Entry("Прочие заклинания и ритуалы", true));
        }
    }
}
