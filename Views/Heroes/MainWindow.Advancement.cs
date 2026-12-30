using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void Reveal(string title,Action<StackPanel,Action> build)
        {
            w.ToastPanel.Children.Clear();
            var blur = new BlurEffect { Radius = 0 };
            page.Effect = blur;
            var banner = Text(title,24,true);
            banner.TextAlignment = TextAlignment.Center;
            var content = Stack();
            var frame = new Border { Background = Paper, BorderBrush = Gold, BorderThickness = new Thickness(2),
                Padding = new Thickness(22), CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, Child = Stack(banner, content) };
            var overlay = new Grid { Background = Brush.Parse("#880A0D15"), Children = {frame} };
            Grid.SetRowSpan(overlay,2);
            w.RootGrid.Children.Add(overlay);
            void Close()
            {
                page.Effect = null;
                w.RootGrid.Children.Remove(overlay);
            }
            long start = Environment.TickCount64;
            DispatcherTimer.Run(() =>
            {
                if (w._pageScroll?.Content != page || !w.IsVisible) { Close(); return false; }
                double t = Math.Min(1, (Environment.TickCount64-start)/1050d);
                double rise = 1 - Math.Pow(1 - Math.Clamp((t-.3)/.7,0,1),3);
                blur.Radius = 8 * Math.Min(1,t*4);
                frame.Opacity = Math.Min(1,t*4);
                frame.Width = Math.Min(w.Bounds.Width-40,420 + 390*rise);
                frame.RenderTransform = new TranslateTransform(0, 60 - 85*rise);
                if (t < 1) return true;
                build(content,Close);
                return false;
            },TimeSpan.FromMilliseconds(16));
        }

        private void Death() => Reveal("✦   ГЕРОЙ ПОГИБ   ✦",(panel,close) =>
        {
            panel.Children.Add(Text($"{hero.Name}  ·  {S.Level} уровень",22,true));
            panel.Children.Add(Text("Лист останется в коллекции. Продолжение игры за этого героя вернёт ему 1 хит и обнулит спасброски от смерти."));
            panel.Children.Add(HeroRow(Button("Создать нового персонажа",() => { close(); w.ShowHeroEditor(null); }),
                Button("Продолжить за этого героя",() => { close(); Commit(() => Life2014.Rise(S)); },true),
                Button("К листу",close)));
        });

        private void LevelUp() => Reveal($"✦   НОВЫЙ УРОВЕНЬ   ·   {S.Level+1}   ✦",(panel,close) =>
        {
            void Choose()
            {
                panel.Children.Clear();
                var list = Stack(Text("Повысить класс",18,true));
                void Advance(HeroClass next)
                {
                    var copy = hero.CopyForEditing();
                    var c = copy.Sheet!.Classes.Find(p => p.Name == next.Name) ?? next;
                    HeroRules2014.Advance(copy.Sheet,c);
                    new Wizard(w,copy,true).AdvancePages(c,panel,close,Choose);
                }
                foreach (var c in S.Classes)
                    list.Children.Add(Button($"{c.Name}   {c.Level} → {c.Level+1}",() => Advance(c),true));
                list.Children.Add(Text("Мультикласс",18,true));
                foreach (var old in S.Classes.Where(c => !HeroRules2014.Meets(c,stats.Abilities)))
                    list.Children.Add(Text("Для выхода из класса · " + old.Name + " · " + old.Requirements));
                var candidates = ClassCatalog.Articles.Select(a => new HeroClass { Name = a.Profile.Name })
                    .Concat(w._library.Classes.Select(c => new HeroClass { Name = c.Name, Custom = c }))
                    .Where(c => S.Classes.All(x => x.Name != c.Name)).ToList();
                var fields = new CollectionFields<HeroClass>(candidates,c => c.Name);
                fields.Text("Требования",c => c.Requirements,search:true);
                w.AddCollection(list,fields,new(),(c,_) =>
                {
                    var add = Button(c.Name,() => Advance(c),enabled:HeroRules2014.CanAdd(S,c,stats));
                    var row = Stack(FieldRow("185,*",add,Text(c.Requirements)));
                    if (c.Custom != null)
                    {
                        var ok = new CheckBox { Content = "Требования подтверждены мастером" };
                        ok.IsCheckedChanged += (_,_) => { c.Approved = ok.IsChecked == true; add.IsEnabled = HeroRules2014.CanAdd(S,c,stats); };
                        row.Children.Add(ok);
                    }
                    else if (!add.IsEnabled) row.Opacity = .48;
                    return row;
                },() => Text("Нет доступных классов"));
                panel.Children.Add(new ScrollViewer { MaxHeight = w.Bounds.Height*.58, Content = list });
                panel.Children.Add(Button("Отмена",close));
            }
            Choose();
        });
    }

    private sealed partial class Wizard
    {
        internal void AdvancePages(HeroClass c, StackPanel host,Action close,Action choose)
        {
            int current = 0;
            var before = Original!.Sheet!;
            var prior = before.Classes.Find(x => x.Name == c.Name);
            int level = c.Level;
            string improvement = $"Повышение/{c.Name}/{level}";
            int Points() => S.Increases.Zip(before.Increases,(a,b) => a-b).Sum();
            void Improvement()
            {
                bool feat = Training2014.Taken(S)>Training2014.Taken(before);
                if (!feat)
                {
                    Note($"Использовано {Points()} из 2. Можно оставить выбор на потом.");
                    foreach (var i in Enumerable.Range(0,6))
                    {
                        var ability = MonsterRules.AbilityNames[i];
                        void Add(int delta)
                        {
                            S.Increases[i] += delta;
                            if (Points()>0) S.Fields[improvement] = "Характеристики"; else S.Fields.Remove(improvement);
                            Render();
                        }
                        var minus = Btn("−",() => Add(-1));
                        var plus = Btn("+",() => Add(1));
                        minus.IsEnabled = S.Increases[i]>before.Increases[i];
                        plus.IsEnabled = Points()<2 && stats.Abilities[ability]<20;
                        Row(w.Card($"{Training2014.Short(ability)}   {stats.Abilities[ability]}"),minus,plus);
                    }
                }
                if (Points() == 0) Feats();
            }
            var error = w.EditorNote();
            var viewport = new ScrollViewer { MaxHeight = w.Bounds.Height * .5 };
            var footer = new WrapPanel { ItemSpacing = 8 };
            host.Children.Clear();
            host.Children.Add(error);
            host.Children.Add(viewport);
            host.Children.Add(footer);
            var title = w.EditorNote();
            host.Children.Insert(0,title);
            void Render()
            {
                var oldOffset = viewport.Offset;
                SpellRules2014.Sync(S,Lib.AllSpells);
                stats = new(S);
                page = new StackPanel { Spacing = 10 };
                var pages = new List<(string Title,Action Show)>();
                if (c.Custom != null || c.Profile.SubclassLevels[0] == level)
                    pages.Add((c.Article?.Subclass ?? "Подкласс",() =>
                    {
                        var names = c.Article?.Subclasses.Select(x => x.Name) ?? c.Custom!.Subclasses.Select(x => x.Name);
                        page.Children.Add(Choice(names.Prepend("—"), c.Subclass, x => c.Subclass = x=="—" ? "" : x));
                        if (c.Official is {} sub) Note(sub.Blocks.FirstOrDefault()?.Text ?? "");
                    }));
                var features = ClassAbilities2014.Known(c).Where(p => p.Level == level).Select(p => p.Feature).ToList();
                var groups = Progression2014.Groups(c,S).Where(g => prior == null ||
                    (Progression2014.Groups(prior,before).FirstOrDefault(old => old.Title == g.Title)?.Count ?? 0) < g.Count).ToList();
                bool selectedSpells = false;
                foreach (var f in features)
                {
                    if (f.Name is "Варианты боевых стилей" or "Варианты метамагии") continue;
                    bool magic = f.Name is "Использование заклинаний" or "Магия договора";
                    selectedSpells |= magic;
                    var group = groups.FirstOrDefault(g => g.Title == ClassAbilities2014.Label(f.Name) || g.Title == "Инфузии изобретателя" && f.Name == "Инфузирование предмета");
                    if (group != null) groups.Remove(group);
                    pages.Add((f.Name + (f.Optional ? " · вариант" : ""),() =>
                    {
                        page.Children.Add(w.CreateFormattedTextBlock(f.Text));
                        if (group != null) Options(c,group);
                        if (magic) Magic();
                        if (f.Name == "БЛАГОСЛОВЕНИЕ ЗНАНИЙ") Knowledge(c);
                        if (f.Name == "Повышение характеристик") Improvement();
                        if (f.Name == "Компетентность") Training();
                    }));
                }
                foreach (var group in groups) pages.Add((group.Title,() => Options(c,group)));
                if (c.Magic != ClassMagic.None && !selectedSpells && SpellRules2014.Rank(c)>0)
                    pages.Add(("Заклинания",Magic));
                if (prior == null || Training2014.Choices(S).Sum(x => x.Count) > Training2014.Choices(before).Sum(x => x.Count)) pages.Add(("Спасброски и навыки",Training));
                pages.Add(("Итог",() =>
                {
                    int i = c.Level-1;
                    Note($"Хиты · {new HeroStats(before).Maximum} → {stats.Maximum}    Мастерство · {FormatModifier(stats.Mastery)}    КД · {stats.Armor}");
                    Row(w.Field($"Кость хитов к{c.Die}",Choice(Enumerable.Range(1,c.Die).Select(n => n.ToString()),c.Dice[i].ToString(),
                        v => c.Dice[i] = int.Parse(v))),Btn("Бросить",() => { c.Dice[i] = Random.Shared.Next(1,c.Die+1); Render(); }));
                    foreach (var group in Progression2014.Groups(c,S))
                        Note(group.Title + " · " + string.Join(", ",group.Chosen(S,c).Select(o => o.Name)));
                    foreach (var pool in HeroRules2014.Pools(S,stats)) Note($"{pool.Name} · {pool.Max}");
                    if (c.Magic != ClassMagic.None) Note(SpellRules2014.Summary(S,c,stats));
                }));
                current = Math.Clamp(current,0,pages.Count-1);
                var active = pages[current];
                title.Text = $"{c.Name} · {level}    {current+1}/{pages.Count}    {active.Title}";
                title.FontSize = 19;
                title.LineHeight = 29;
                active.Show();
                viewport.Content = page;
                viewport.UpdateLayout();
                viewport.Offset = oldOffset;
                footer.Children.Clear();
                void Change(int step)
                {
                    error.Text = "";
                    current += step;
                    viewport.ScrollToHome();
                    Render();
                }
                footer.Children.Add(Btn(current == 0 ? "К выбору класса" : "← Назад",() => { if (current == 0) choose(); else Change(-1); }));
                if (current < pages.Count-1) footer.Children.Add(Btn("Далее →",() =>
                {
                    if (current == 0 && c.Custom == null && c.Profile.SubclassLevels[0] == level && c.Official == null)
                    { error.Text = "Сначала выберите подкласс."; return; }
                    Change(1);
                },true));
                else footer.Children.Add(Btn("Получить уровень",() =>
                {
                    string? problem = HeroRules2014.Error(hero) ?? Progression2014.Missing(S,c,prior) ?? SpellRules2014.Validate(S,before);
                    if (problem != null) { error.Text = problem; return; }
                    var revision = S.Revision;
                    Finish(false);
                    if (Original!.Sheet!.Revision != revision) close();
                    else error.Text = w._status?.Text ?? "Не удалось сохранить уровень.";
                },true));
                footer.Children.Add(Btn("Отмена",close));
            }
            promotion = Render;
            Render();
        }
    }
}
