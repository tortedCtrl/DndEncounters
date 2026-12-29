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
            w._editingSheet = true;
            w._refreshSheet = null;
            while (body.Children.Count > 1) body.Children.RemoveAt(1);
            var editor = Stack();
            editor.Tag = w._pageScroll;
            body.Children.Add(editor);
            var copy = hero.CopyForEditing();
            copy.Sheet!.Step = section;
            new Wizard(w,copy,true,editor).BeginEdit(tab);
            w._pageScroll?.ScrollToHome();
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
            SpellRules2014.Sync(S, Lib.Spells);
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
            void Cancel()
            {
                w._editingSheet = false;
                w.ShowSheet(Original!,editTab);
            }
            WrapPanel SaveRow() => HeroRow(Btn("Сохранить изменения",() => Finish(false),true),
                w.ConfirmHeroAction("Отменить правку",Cancel));
            editHost.Children.Add(SaveRow());
            editHost.Children.Add(HeroRow(SheetTabs.Select((name,i) => Btn(name,() =>
            {
                editTab = i;
                S.Step = new[] {0,7,8,4,9}[i];
                ShowInline();
                host.ScrollToHome();
            },editTab == i)).ToArray()));
            editHost.Children.Add(w._status);
            page = new StackPanel();
            AddConstructors();
            editHost.Children.Add(page);
            int[] sections = editTab switch
            {
                0 => [0,3,10,5,6],
                1 => [7],
                2 => [8],
                3 => [4,1,2],
                _ => [9]
            };
            foreach (var section in sections)
            {
                page = new StackPanel { Spacing = 9, HorizontalAlignment = HorizontalAlignment.Stretch };
                Section(section);
                var title = section == 10 ? "Показатели и хиты" : HeroSteps[section];
                if (section == 10)
                {
                    Row(w.Field("Текущие хиты",Edit((S.Current ?? stats.Maximum).ToString(),x => { if (int.TryParse(x,out int n) && n >= 0) S.Current = n; })),
                        w.Field("Временные хиты",Edit(S.Temporary.ToString(),x => { if (int.TryParse(x,out int n) && n >= 0) S.Temporary = n; })));
                    Fields("Поправка хитов");
                }
                if (sections.Length == 1) editHost.Children.Add(page);
                else
                {
                    bool expanded = editSections.TryGetValue(section,out var previous) ? previous.IsVisible : section == S.Step || section == 0;
                    editSections[section] = page;
                    editHost.Children.Add(w.Collapsible(title,page,expanded));
                }
            }
            editHost.Children.Add(SaveRow());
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
