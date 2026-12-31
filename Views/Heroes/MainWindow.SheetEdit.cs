using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private bool _editingSheet;
    private static readonly string[] SheetTabs = ["I   Лист","II   Снаряжение","III   Заклинания","IV   Умения","V   Личность"];
    private bool BlockSheetExit()
    {
        if (!_editingSheet) return false;
        ShowToast(new TextBlock { Text = "ВЫ НЕ СОХРАНИЛИ ИЗМЕНЕНИЯ\nСохраните лист или отмените правку.",
            TextWrapping = TextWrapping.Wrap,FontWeight = FontWeight.Bold });
        return true;
    }

    private sealed partial class SheetView
    {
        private void EditHere(int section)
        {
            flushHistory?.Invoke();
            var copy = hero.CopyForEditing();
            copy.Sheet!.Step = section;
            w._editingSheet = true;
            new Wizard(w,copy,true,page).BeginEdit(tab);
        }
    }

    private sealed partial class Wizard
    {
        private int editTab;
        private readonly Dictionary<int,StackPanel> editSections = [];
        private Action? promotion;
        internal void BeginEdit(int tab)
        {
            editTab = tab;
            ShowInline();
        }

        private void ShowInline()
        {
            var host = (ScrollViewer)editHost!.Tag!;
            w._pageScroll = host;
            if (w.ContentHost.Content != host) w.ContentHost.Content = host;
            editHost.Children.Clear();
            w._status = w.EditorNote();
            var sources = TrainingSources();
            if (previousTraining != null && previousTraining != sources) Training2014.Normalize(S);
            previousTraining = sources;
            Loadout2014.Normalize(S);
            SpellRules2014.Sync(S, Lib.AllSpells);
            stats = new(S);
            if (editTab == 3)
                open = (_,title,build) =>
                {
                    var note = w._status;
                    var detail = build(ShowInline);
                    if (detail.Tag is ScrollViewer nested) nested.Content = null;
                    w._status = note;
                    editHost.Children.Clear();
                    editHost.Children.Add(detail);
                    w._pageScroll = host;
                    host.ScrollToHome();
                };
            new SheetView(w,hero,editTab,this).Render(false,editHost);
        }

        internal void ChangeTab(int i)
        {
            editTab = i;
            S.Step = new[] {0,7,8,4,9}[i];
            ShowInline();
            w._pageScroll?.ScrollToHome();
        }

        internal void Change(Action change)
        {
            change();
            Refresh();
        }

        internal Control SaveRow() => HeroRow(Btn("Сохранить изменения",() => Finish(false),true),
            w.ConfirmHeroAction("Отменить правку",() =>
            {
                w._editingSheet = false;
                w.ShowSheet(Original!,editTab);
            }));

        internal TextBox Value(string key,string hint)
        {
            var input = Edit(S.Get(key), value => S.Fields[key] = value);
            input.Watermark = hint;
            input.TextAlignment = TextAlignment.Center;
            ToolTip.SetTip(input,key + " · оставьте пустым для автоматического расчёта");
            return input;
        }

        internal Control Ability(int index)
        {
            var score = S.Scores[index];
            var options = S.Method switch
            {
                ScoreMethod.Manual => Enumerable.Range(1,30),
                ScoreMethod.Buy => Enumerable.Range(8,8).Where(n => HeroRules2014.Cost(S.Scores) -
                    HeroRules2014.Cost([score]) + HeroRules2014.Cost([n]) <= 27),
                _ => S.Scores.Distinct().OrderDescending()
            };
            return Choice(options.Select(n => n.ToString()),score.ToString(),
                value => HeroRules2014.SetBase(S,index,int.Parse(value)));
        }

        internal Control HitPoints() => new StackPanel
        {
            Spacing = 5, Children =
            {
                w.Field("Текущие",Edit((S.Current ?? stats.Maximum).ToString(),x => { if (int.TryParse(x,out int n) && n >= 0) S.Current = n; })),
                w.Field("Максимум",Value("Максимум хитов",stats.Maximum.ToString())),
                w.Field("Временные",Edit(S.Temporary.ToString(),x => { if (int.TryParse(x,out int n) && n >= 0) S.Temporary = n; })),
                Entry("Поправка хитов")
            }
        };

        internal Control EditTraits()
        {
            page = new StackPanel { Spacing = 9 };
            page.Children.Add(w.Field("Тёмное зрение, фт.", Value("Тёмное зрение",stats.Darkvision.ToString())));
            Proficiencies();
            return page;
        }

        internal Control Editor(int section, bool expanded = false)
        {
            page = new StackPanel { Spacing = 9, HorizontalAlignment = HorizontalAlignment.Stretch };
            if (section == -1) AddConstructors();
            else Section(section);
            if (section is -1 or 0) return page;
            var title = section == 10 ? "Показатели и хиты" : HeroSteps[section];
            if (editSections.TryGetValue(section,out var previous)) expanded = previous.IsVisible;
            editSections[section] = page;
            return w.Collapsible(title,page,expanded);
        }

        private void Options(HeroClass c,Progression2014.Group group)
        {
            Note($"{group.Title} · выберите {group.Count}");
            var taken = group.Chosen(S,c).Select(o => o.Name).ToHashSet();
            if (group.Title is "Боевое превосходство" or Progression2014.Technique)
                foreach (var other in Progression2014.Groups(c,S).Where(g => g.Title != group.Title &&
                    g.Title is "Боевое превосходство" or Progression2014.Technique))
                    taken.UnionWith(other.Chosen(S,c).Select(o => o.Name));
            foreach (int i in Enumerable.Range(0,group.Count))
            {
                string key = group.Key(c,i);
                var current = S.Get(key);
                var choices = group.Options.Where(o => o.Name == current || !taken.Contains(o.Name) &&
                    (group.Title != Progression2014.Fighting || !Progression2014.Style(S,o.Name))).ToArray();
                string Label(Progression2014.Option o) => o.Name + (o.Variant ? "  (вариант)" : "");
                var selected = choices.FirstOrDefault(o => o.Name == current);
                var combo = Choice(choices.Select(Label).Prepend("—"),selected == null ? "—" : Label(selected),
                    label => S.Fields[key] = choices.FirstOrDefault(o => Label(o) == label)?.Name ?? "");
                page.Children.Add(combo);
                if (selected != null) page.Children.Add(w.CreateFormattedTextBlock(selected.Text));
            }
            var help = new StackPanel { Spacing = 6 };
            foreach (var opt in group.Options)
                help.Children.Add(w.Collapsible(opt.Name + (opt.Variant ? " · вариант" : ""),w.CreateFormattedTextBlock(opt.Text),false));
            page.Children.Add(w.Collapsible("Описание вариантов",help,false));
        }
    }
}
