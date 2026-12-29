using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class Wizard
    {
        private bool homebrewApproved;
        private void AddClass(HomebrewClass custom)
        {
            var next = new HeroClass { Name = custom.Name, Custom = custom, Approved = homebrewApproved };
            if (HeroRules2014.CanAdd(S, next, stats)) HeroRules2014.Advance(S, next);
            else S.Step = 4;
        }

        private void Knowledge(HeroClass c)
        {
                if (c.Custom == null && c.Subclass == "Домен знаний")
                    foreach (var i in new[] {1,2})
                    {
                        var skills = new[] { "История","Магия","Природа","Религия" }.Where(n => n != S.Get($"Знания/{3-i}"));
                        page.Children.Add(w.Field($"Благословение знаний · {i}", Choice(skills.Prepend("—"), S.Get($"Знания/{i}"),
                            n => S.Fields[$"Знания/{i}"] = n == "—" ? "" : n)));
                    }
        }

        private void Classes()
        {
            if (S.Get("Исходный уровень").Length > 0) Note($"Уровень прежней карточки · {S.Get("Исходный уровень")}. Распределите его по классам.");
            Note("Первая кость максимальная. Далее используется среднее с округлением вверх. Можно бросить кость или выбрать значение вручную.");
            foreach (var c in S.Classes)
            {
                var advance = Btn($"Повысить · {c.Name} {c.Level} → {c.Level + 1}", () =>
                {
                    HeroRules2014.Advance(S, c);
                    Refresh();
                }, true);
                advance.IsEnabled = S.Level < 20;
                Row(advance, Btn("− уровень", () =>
                {
                    if (c.Level == 1)
                    {
                        if (c==S.Classes[0] && c.Custom==null)
                            foreach (int i in Enumerable.Range(0,StartingGear2014.Groups(c.Name).Length))
                                StartingGear2014.Select(S,$"Комплект/{c.Name}/{i}",null);
                        S.Classes.Remove(c);
                    }
                    else
                    {
                        c.Dice.RemoveAt(c.Level - 1);
                        c.Spent = Math.Min(c.Spent, c.Level);
                        if (c.Article != null && c.Level < c.Profile.SubclassLevels[0]) c.Subclass = "";
                    }
                    if (S.Classes.Count > 0) S.Classes[0].Dice[0] = S.Classes[0].Die;
                    Refresh();
                }));
                Note($"{c.Name} · к{c.Die} · {c.Requirements}\n{(c.Custom == null ? ClassRules2014.Hint(c.Profile, c.Level, c.Magic) : c.Custom.Levels[c.Level - 1].Features)}");
                if (c.Custom == null && c.Profile.ImprovesAt(c.Level))
                    Row(Btn("Повысить характеристики", () => Go(3)), Btn("Выбрать черту", () => featList?.BringIntoView()));
                if (c.Custom != null)
                {
                    var approved = new CheckBox { Content = "Мастер подтвердил требования этого класса", IsChecked = c.Approved };
                    approved.IsCheckedChanged += (_, _) => { c.Approved = approved.IsChecked == true; Refresh(); };
                    Row(approved, Btn("Создать подкласс", () =>
                    {
                        var owner = Lib.Classes.Find(x => x.Id == c.Custom.Id) ?? c.Custom;
                        EditSubclass(owner);
                    }));
                }
                if (c.Custom != null || c.Profile.SubclassLevels[0] <= c.Level)
                {
                    var names = c.Article?.Subclasses.Select(x => x.Name) ?? c.Custom!.Subclasses.Select(x => x.Name);
                    page.Children.Add(w.Field(c.Article?.Subclass ?? "Подкласс",
                        Choice(names.Prepend("—"), c.Subclass.Length == 0 ? "—" : c.Subclass, x => c.Subclass = x == "—" ? "" : x)));
                    Note(c.Official?.Features.GetValueOrDefault(c.Level) ?? c.Specialization?.Levels[c.Level-1].Features ?? "");
                }
                Knowledge(c);
                foreach (var group in Progression2014.Groups(c,S)) Options(c,group);
                var dice = new StackPanel { Spacing = 5 };
                foreach (var i in Enumerable.Range(0, c.Level))
                {
                    if (c == S.Classes[0] && i == 0) continue;
                    var choice = Choice(Enumerable.Range(1, c.Die).Select(n => n.ToString()), c.Dice[i].ToString(),
                        v => c.Dice[i] = int.Parse(v));
                    dice.Children.Add(FieldRow("*,*,*,*", w.Card($"Ур. {i+1}"), choice,
                        Btn($"Бросить к{c.Die}", () => { c.Dice[i] = Random.Shared.Next(1, c.Die + 1); Refresh(); }),
                        Btn("Среднее", () => { c.Dice[i] = c.Die / 2 + 1; Refresh(); })));
                }
                if (dice.Children.Count > 0)
                    page.Children.Add(w.Collapsible($"Кости хитов · {string.Join(" + ", c.Dice)}", dice, false));
            }
            Feats();
            if (S.Level >= 20) return;
            Note(S.Level == 0 ? "Выберите первый класс" : "Мультикласс · нужны характеристики текущих классов и нового. Серые варианты недоступны.");
            if (S.Classes.Any(c => !HeroRules2014.Meets(c, stats.Abilities)))
                Note("Не выполнены условия выхода из класса · " + string.Join(", ", S.Classes.Where(c => !HeroRules2014.Meets(c, stats.Abilities)).Select(c => c.Name)));
            Control Option(HeroClass c)
            {
                var add = Btn("Выбрать", () => { HeroRules2014.Advance(S, c); Refresh(); });
                var read = Btn(c.Name, () => open(c, c.Name, back =>
                {
                    var status = w._status;
                    var detail = c.Article != null ? w.ClassArticlePage(c.Article, back) : w.NewPage();
                    w._status = status;
                    if (c.Custom != null)
                    {
                        detail.Children.Add(w.Heading(c.Name, c.Custom.Description));
                        foreach (var level in c.Custom.Levels.Where(x => x.HasContent))
                            detail.Children.Add(w.Card(level.Features, level.Description));
                    }
                    var choose = Btn("Выбрать класс", () => { HeroRules2014.Advance(S, c); Refresh(); }, true);
                    choose.IsEnabled = add.IsEnabled;
                    detail.Children.Insert(0, HeroRow(Btn("К выбору", back), choose));
                    return detail;
                }));
                add.IsEnabled = HeroRules2014.CanAdd(S, c, stats);
                return new StackPanel
                {
                    Opacity = add.IsEnabled ? 1 : .65,
                    Children = { FieldRow("190,*,Auto", read, new TextBlock { Text = $"к{c.Die}   ·   {c.Requirements}", TextWrapping = TextWrapping.Wrap }, add) }
                };
            }
            w.AddCollection(page, LibraryClassFields(), new(), (p, _) => Option(new() { Name = p.Name }),
                () => w.Card("Нет подходящих классов"));
            if (Lib.Classes.Count == 0) return;
            if (S.Classes.Count > 0)
            {
                var approve = new CheckBox { Content = "Мастер разрешил добавление выбранного ниже класса Homebrew", IsChecked = homebrewApproved };
                approve.IsCheckedChanged += (_, _) => { homebrewApproved = approve.IsChecked == true; Refresh(); };
                Row(approve);
            }
            w.AddCollection(page, ClassFields(Lib.Classes), new(), (c, _) => Option(new() { Name = c.Name, Custom = c, Approved = homebrewApproved }),
                () => w.Card("Классы Homebrew не найдены"));
        }
    }
}
