using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Text.Json;

namespace DndEncounters;

public partial class MainWindow
{
    private static readonly string[] HeroSteps = ["Герой", "Раса", "Предыстория", "Характеристики", "Классы",
        "Спасброски и навыки", "Владения", "Инвентарь", "Магия", "Личность", "Итог"];
    private static readonly string[] Alignments = ["Законно-доброе", "Нейтрально-доброе", "Хаотично-доброе", "Законно-нейтральное",
        "Нейтральное", "Хаотично-нейтральное", "Законно-злое", "Нейтрально-злое", "Хаотично-злое", "Без мировоззрения"];
    private static readonly string[] PortraitFields = ["Вера", "Образ жизни", "Возраст", "Рост", "Вес", "Глаза", "Кожа", "Волосы", "Пол", "Фракция", "Титул"];
    private static readonly string[] Biography = ["Внешность", "Черты характера", "Идеалы", "Привязанности",
        "Слабости", "История персонажа", "Союзники и организации", "Символ организации", "Дополнительные умения",
        "Сокровища", "Заметки"];
    private static readonly string[] Coins = ["ММ", "СМ", "ЭМ", "ЗМ", "ПМ"];

    private static WrapPanel HeroRow(params Control[] controls)
    {
        var row = new WrapPanel();
        foreach (var c in controls)
        {
            c.Margin = new Thickness(0, 3, 7, 3);
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        return row;
    }

    private Button ConfirmHeroAction(string label, Action action)
    {
        var button = ActionButton(label, () => { });
        button.Content = label;
        button.Click += (_, _) =>
        {
            if (Equals(button.Content, "Подтвердить")) action();
            else button.Content = "Подтвердить";
        };
        return button;
    }

    private bool WriteDraft(Hero hero, bool discard = false)
    {
        var list = _library.Drafts.Where(d => d.Id != hero.Id).ToList();
        if (!discard) list.Add(hero);
        try { _store.Save("hero_drafts.json", list, hero.Id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowStatus($"Черновик не сохранён. {ex.Message}", true);
            return false;
        }
        _library.Drafts.Clear();
        _library.Drafts.AddRange(list);
        return true;
    }

    private bool SaveSheet(Hero h)
    {
        if (_sheetBattle is {} battle)
        {
            var member = battle.ActiveCombat.Heroes.Find(m => m.HeroId == h.Id);
            if (member?.BattleHero is not {} old || old.Sheet!.Revision != h.Sheet!.Revision) return false;
            h.Sheet.Revision = Guid.NewGuid();
            SetBattleHero(member,h.CopyForEditing());
            if (SaveCombat(battle)) return true;
            SetBattleHero(member,old);
            h.Sheet.Revision = old.Sheet.Revision;
            return false;
        }
        var list = _heroes.ToList();
        int i = list.FindIndex(x => x.Id == h.Id);
        if (i >= 0 && list[i].Sheet?.Revision != h.Sheet!.Revision && list[i].Sheet != null)
        {
            ShowStatus("Лист изменился с момента создания черновика. Сохраните под новым именем как копию.", true);
            return false;
        }
        var previous = h.Sheet!.Revision;
        h.Sheet.Revision = Guid.NewGuid();
        if (i < 0) list.Add(h);
        else list[i] = h;
        if (!TrySaveHeroes(list, h.Id))
        {
            h.Sheet.Revision = previous;
            return false;
        }
        _heroes.Clear();
        _heroes.AddRange(list);
        return true;
    }

    internal static int DraftStep(CharacterSheet? sheet) => sheet switch
    {
        null => 0,
        { WizardVersion: 0, Step: >= 5 } => sheet.Step + 2,
        { WizardVersion: 0, Step: >= 2 } => sheet.Step + 1,
        _ => sheet.Step
    };

    private void ShowHeroEditor(Hero? existing, int? step = null)
    {
        bool resume = existing != null && _library.Drafts.Contains(existing);
        bool edit = existing?.Sheet != null && !resume;
        var h = existing?.CopyForEditing() ?? new Hero();
        if (h.Sheet == null)
        {
            h.Sheet = new();
            if (existing != null)
            {
                h.Sheet.Fields["Максимум хитов"] = h.MaxHitPoints?.ToString() ?? "";
                h.Sheet.Fields["Инициатива"] = h.InitiativeBonus.ToString();
                h.Sheet.Fields["Исходный уровень"] = h.Level?.ToString() ?? "";
            }
        }
        if (resume) h.Sheet.Step = DraftStep(h.Sheet);
        if (!resume) h.Sheet.WizardVersion = 1;
        if (step != null) h.Sheet.Step = step.Value;
        new Wizard(this, h, edit).Show();
    }

    private sealed partial class Wizard(MainWindow w, Hero hero, bool edit, StackPanel? editHost = null)
    {
        private CharacterSheet S => hero.Sheet!;
        private StackPanel page = null!;
        private HeroStats stats = null!;
        private Button Btn(string label, Action action, bool primary = false) => w.ActionButton(label, action, primary);
        private void Note(string text) => page.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 21 });
        private void Row(params Control[] controls) => page.Children.Add(HeroRow(controls));
        private bool Save()
        {
            hero.Level = S.Level;
            if (edit) return true;
            bool saved = w.WriteDraft(hero);
            if (saved) w.ShowStatus("Черновик сохранён");
            return saved;
        }
        private void Refresh()
        {
            var offset = w._pageScroll?.Offset ?? default;
            Show();
            if (w._pageScroll is { } scroll)
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (w._pageScroll == scroll) scroll.Offset = offset;
                }, Avalonia.Threading.DispatcherPriority.Loaded);
        }
        private void Go(int step) { S.Step = step; if (edit && step == 3) editTab = 0; Show(); w._pageScroll?.ScrollToHome(); }
        private TextBox Edit(string value, Action<string> changed, bool multi = false)
        {
            var box = w.Input("", multiline: multi, text: value);
            box.TextChanging += (_, _) => { changed(box.Text ?? ""); Save(); };
            return box;
        }
        private Control Entry(string key, bool multi = false) =>
            w.Field(key, Edit(S.Get(key), value => S.Fields[key] = value, multi));
        private void Fields(params string[] labels)
        {
            foreach (var group in labels.Chunk(3))
                page.Children.Add(FieldRow(string.Join(",", group.Select(_ => "*")), group.Select(k => Entry(k)).ToArray()));
        }
        private ComboBox Choice(IEnumerable<string> options, string value, Action<string> change)
        {
            var box = w.Select(options, "Выберите");
            box.SelectedItem = value;
            box.SelectionChanged += (_, _) =>
            {
                if (box.SelectedItem is string v && v != value) { change(v); Refresh(); }
            };
            return box;
        }

        private TabControl? tabs;
        private Action<object, string, Func<Action, StackPanel>> open = null!;
        private Hero? Original => w.SheetHeroes.Find(h => h.Id == hero.Id);

        private string? previousTraining;
        private string TrainingSources() => string.Join("/", S.Classes.Select(c => $"{c.Name}/{c.Level}/{c.Subclass}")) +
            $"|{S.Race?.Id}|{S.Background?.Id}|{S.Get("Подраса")}|{string.Join("/", S.Feats.Select(f => f.Id))}|" +
            string.Join("/", S.Fields.Where(x => x.Key.StartsWith("Знания/") || x.Key.Contains("/skill") || x.Key.EndsWith("/expert")));

        public void Show()
        {
            S.Step = Math.Clamp(S.Step, 0, HeroSteps.Length - 1);
            if (promotion != null) { promotion(); return; }
            if (editHost != null) { ShowInline(); return; }
            page = w.NewPage();
            page.HorizontalAlignment = HorizontalAlignment.Stretch;
            page.Spacing = 13;
            tabs = S.Step == 4 ? w.ArticleTabs(page, edit ? "Лист · классы" : "Выбор класса", out open) : null;
            var sources = TrainingSources();
            if (previousTraining != null && previousTraining != sources) Training2014.Normalize(S);
            previousTraining = sources;
            S.WizardVersion = 1;
            Loadout2014.Normalize(S);
            SpellRules2014.Sync(S, Lib.AllSpells);
            stats = new(S);
            page.Children.Add(w.Heading($"{S.Step + 1} / {HeroSteps.Length}   ·   {HeroSteps[S.Step]}",
                $"D&D 2014   /   {hero.Name}   ·   Уровень {S.Level}   ·   КД {stats.Armor}   ·   Хиты {stats.Maximum}   ·   Инициатива {FormatModifier(stats.InitiativeBonus)}"));
            AddConstructors();
            var steps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var (label, i) in HeroSteps.Select((label, i) => (label, i)))
                steps.Children.Add(Btn(label, () => Go(i), i == S.Step));
            page.Children.Add(new ScrollViewer { Content = steps,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
            steps.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => steps.Children[S.Step].BringIntoView());
            w._status = w.EditorNote();
            page.Children.Add(w._status);
            Section(S.Step);
            var back = Btn("←", () => Go(S.Step - 1));
            back.IsEnabled = S.Step > 0;
            var later = Btn("Продолжить позже", () => { if (Save()) w.ShowHeroCollection(); });
            if (S.Step < HeroSteps.Length - 1)
            {
                var next = Btn("→", () => Go(S.Step + 1), true);
                next.MinWidth = back.MinWidth = 40;
                next.Padding = back.Padding = new Thickness(6);
                ToolTip.SetTip(next, "Следующий шаг");
                ToolTip.SetTip(back, "Предыдущий шаг");
                page.Children.Add(FieldRow("Auto,*,Auto", back, later, next));
            }
            else Row(back, later, Btn("Сохранить и открыть лист", () => Finish(false), true));
            if (tabs != null) w.ShowScreen(tabs, ScreenLevel.Editor);
            else w.SetPage(page);
            if (S.Step != 0 || w._library.Drafts.Any(d => d.Id == hero.Id) || S.Classes.Count > 0 ||
                !string.IsNullOrEmpty(hero.ImagePath) || S.Race != null || S.Background != null || S.Feats.Count + S.Gear.Count + S.Spells.Count > 0)
                Save();
        }

        private void Section(int section)
        {
            switch (section)
            {
                case 0: Identity(); break;
                case 1: Race(); break;
                case 2: Background(); break;
                case 3: Abilities(); break;
                case 4: Classes(); break;
                case 5: Training(); break;
                case 6: Proficiencies(); break;
                case 7: Inventory(); break;
                case 8: Magic(); break;
                case 9:
                    page.Children.Add(w.Field("Мировоззрение", Choice(Alignments.Append(S.Get("Мировоззрение")).Distinct(),
                        S.Get("Мировоззрение"), v => S.Fields["Мировоззрение"] = v)));
                    Fields(PortraitFields);
                    foreach (var k in Biography) page.Children.Add(Entry(k, true));
                    break;
                case 10: Summary(); break;
            }
        }

        private void Identity()
        {
            page.Children.Add(FieldRow("2*,*,*", w.Field("Имя героя", Edit(hero.Name, v => hero.Name = v), true), Entry("Игрок"), Entry("Опыт")));

            if (w.TryLoadBitmap(hero.ImagePath) is { } bitmap)
                page.Children.Add(new Image { Source = bitmap, Height = 145, Stretch = Stretch.Uniform });
            Row(Btn("Портрет…", async () =>
            {
                var file = await w.PickImageFileAsync("Выберите изображение героя");
                if (file != null && w.ImportPickedImage(file) is { } path) { hero.ImagePath = path; Refresh(); }
            }), Btn("Убрать портрет", () => { hero.ImagePath = ""; Refresh(); }));
        }

        private void Summary()
        {
            Note($"{hero.Name}   ·   {S.Race?.Name ?? S.Get("Раса")}   ·   {S.Background?.Name ?? S.Get("Предыстория")}\n" +
                string.Join("  /  ", S.Classes.Select(c => $"{c.Name} {c.Level} {c.Subclass}")));
            Note(string.Join("   ·   ", stats.Abilities.Select(p => $"{Training2014.Short(p.Key)} {p.Value} ({FormatModifier(stats.Mod(p.Key))})")));
            Note($"Бонус мастерства +{stats.Mastery}   ·   Пассивное восприятие {stats.Passive}\n" +
                $"Черты {S.Feats.Count}   ·   Снаряжение {S.Gear.Count}   ·   Заклинания {S.Spells.Count}");
            Note("Оставьте поля пустыми для автоматического расчёта. Укажите базовые значения до эффектов.");
            if (editHost != null) Fields("Досягаемость","Тёмное зрение","Пассивное восприятие","Бонус урона","Бонус атаки","Атака заклинанием");
            else Fields("Максимум хитов", "КД", "Инициатива", "Скорость", "Досягаемость", "Тёмное зрение",
                "Мастерство", "Пассивное восприятие", "Бонус урона", "Бонус атаки", "Атака заклинанием", "СЛ заклинаний");
            if (w.SheetHeroes.Find(h => h.Id == hero.Id)?.Sheet == null)
            {
                Note("Начальное состояние · без изменений герой начинает с полными хитами.");
                Fields("Текущие хиты", "Временные хиты");
                var check = new CheckBox { Content = "Вдохновение", IsChecked = S.Inspired };
                check.IsCheckedChanged += (_, _) => { S.Inspired = check.IsChecked == true; Save(); };
                Row(check, w.Field("Спасброски от смерти · успехи", Choice(["0", "1", "2", "3"], S.Successes.ToString(), v => S.Successes = int.Parse(v))),
                    w.Field("Провалы", Choice(["0", "1", "2", "3"], S.Failures.ToString(), v => S.Failures = int.Parse(v))));
            }
            if (HeroRules2014.Error(hero) is { } error) Note(error);
            if (w.SheetHeroes.Find(h => h.Id == hero.Id)?.Sheet is { } saved && saved.Revision != S.Revision)
            {
                Note("Готовый лист уже изменился. Черновик можно сохранить отдельно.");
                Row(Btn("Сохранить копию", () => Finish(true)));
            }
        }

        private void Finish(bool copy)
        {
            void Error(string message)
            {
                w.ShowStatus(message, true);
                w._pageScroll?.ScrollToHome();
            }
            Loadout2014.Normalize(S);
            SpellRules2014.Sync(S, Lib.AllSpells);
            if (HeroRules2014.Error(hero) is { } error) { Error(error); return; }
            if (Training2014.Taken(S) > Math.Max(Training2014.FeatSlots(S), Original?.Sheet is {} old ? Training2014.Taken(old) : 0))
            { Error("Лишняя черта. Проверьте происхождение и повышения на вкладке «Классы»."); return; }
            foreach (var c in S.Classes)
                if (Progression2014.Missing(S,c,Original?.Sheet?.Classes.Find(p => p.Name == c.Name)) is {} missing)
                { Error($"{c.Name} · {missing} Откройте раздел «Классы»."); return; }
            if (SpellRules2014.Validate(S, Original?.Sheet) is { } problem) { Error(problem); return; }
            var result = hero.CopyForEditing();
            if (copy) result.Id = Guid.NewGuid();
            var previous = w.SheetHeroes.Find(x => x.Id == hero.Id);
            var sheet = result.Sheet!;
            var final = new HeroStats(sheet);
            bool levelUp = previous?.Sheet != null && sheet.Level > previous.Level;
            if (previous?.Sheet == null)
            {
                sheet.Current = sheet.Number("Текущие хиты", final.Maximum);
                sheet.Temporary = sheet.Number("Временные хиты");
                sheet.Fields.Remove("Текущие хиты");
                sheet.Fields.Remove("Временные хиты");
            }
            if (levelUp && sheet.Current > 0)
                sheet.Current = (int)Math.Min(final.Maximum, (long)sheet.Current + Math.Max(0, final.Maximum - (previous!.MaxHitPoints ?? 0)));
            if (sheet.Current > 0) sheet.Successes = sheet.Failures = 0;
            final.Sync(result);
            result.Name = result.Name.Trim();
            sheet.Step = 0;
            if (!w.SaveSheet(result)) { w._pageScroll?.ScrollToHome(); return; }
            var removed = edit || w.WriteDraft(hero, true);
            w._editingSheet = false;
            w.ShowSheet(result, edit ? editTab : 0);
            if (!removed) w.ShowStatus("Герой сохранён. Не удалось убрать черновик.", true);
        }
    }
}
