using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia;
using static DndEncounters.Training2014;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class Wizard
    {
        private Control? featList;
        private void Feats()
        {
            int slots = FeatSlots(S);
            if (promotion != null) slots = Math.Min(slots,Taken(Original!.Sheet!)+1);
            if (slots == 0 && S.Feats.Count == 0) return;
            featList = w.Card("Черты", $"Выбрано {Taken(S)} из {slots} · черта за уровень заменяет повышение характеристик.");
            page.Children.Add(featList);
            foreach (var f in S.Feats)
            {
                if (promotion != null && Original!.Sheet!.Feats.Any(o => o.Id == f.Id)) continue;
                if (Granted(S, f)) Note($"{f.Name} · от предыстории");
                else Row(Btn($"{f.Name}  ×", () => { S.Feats.Remove(f); Refresh(); }));
                if (f.Rules?.Meets(S, stats) == false) Note($"Требуется · {f.Prerequisites}");
                OriginOptions(f);
            }
            if (Taken(S) >= slots) return;
            Pick("Выбрать черту", FeatFields(Lib.Feats.Concat(OriginCatalog.Books.Feats).Where(f =>
                (f.Repeatable || S.Feats.All(x => x.Id != f.Id)) && !(f.MinimumLevel > S.Level) && f.Rules?.Meets(S,stats) != false)),
                f => f.Label, f => S.Feats.Add(f), f => $"{f.Prerequisites} {f.DisplayDescription()}", true);
        }

        private void Training()
        {
            var choices = Choices(S).ToList();
            var allowed = choices.SelectMany(c => c.Names).ToHashSet();
            if (S.Saves.Count > 0 || !Fits(S, S.Skills) || S.Skills.Any(stats.FixedTraining) || S.Expertise.Count > Expertise(S))
            {
                Note("В старом листе есть ручные владения. Можно пересчитать их по текущим правилам.");
                Row(w.ConfirmHeroAction("Пересчитать владения", () => { Normalize(S); Refresh(); }));
            }
            var fixedSkills = MonsterRules.SkillAbilities.Keys.Where(stats.FixedTraining).ToList();
            Note("Спасброски · владение даёт первый класс и выбранные особенности");
            Row(MonsterRules.AbilityNames.Where(stats.FixedTraining).Select(a =>
                w.Card($"{Short(a)}  {FormatModifier(stats.Saving(a))}")).ToArray());
            if (fixedSkills.Count > 0) Note("Уже получены · повторно выбирать их не нужно");
            var list = new StackPanel { Spacing = 5 };
            var count = w.EditorNote();
            var checkboxes = new List<(string Key, CheckBox Skill, CheckBox Expert)>();
            bool updating = false;
            void Update()
            {
                updating = true;
                stats = new(S);
                int max = Expertise(S);
                count.Text = $"Выбрано по классу {S.Skills.Count} из {choices.Sum(x => x.Count)}   ·   Компетентность {S.Expertise.Count} из {max}";
                foreach (var (key, skill, expert) in checkboxes)
                {
                    bool tool = key == "Воровские инструменты";
                    bool granted = tool || stats.FixedTraining(key);
                    var trained = granted || S.Skills.Contains(key);
                    skill.Content = tool ? key : $"{SkillLabel(key)}   {FormatModifier(stats.SkillBonus(key))}";
                    skill.IsChecked = trained;
                    skill.IsEnabled = !granted && (S.Skills.Contains(key) || Fits(S, S.Skills.Append(key)));
                    expert.IsVisible = max > 0 || stats.FixedExpertise(key);
                    expert.IsChecked = S.Expertise.Contains(key) || stats.FixedExpertise(key);
                    expert.IsEnabled = trained && !stats.FixedExpertise(key) && (S.Expertise.Contains(key) || S.Expertise.Count < max);
                }
                updating = false;
            }
            void Option(string key)
            {
                var skill = new CheckBox();
                var expert = new CheckBox { Content = "Компетентность" };
                void Bind(CheckBox box, HashSet<string> set)
                {
                    box.IsCheckedChanged += (_, _) =>
                    {
                        if (updating) return;
                        if (box.IsChecked == true) set.Add(key);
                        else { set.Remove(key); S.Expertise.Remove(key); }
                        Update();
                        Save();
                    };
                }
                Bind(skill, S.Skills);
                Bind(expert, S.Expertise);
                checkboxes.Add((key, skill, expert));
                list.Children.Add(FieldRow("2*,*", skill, expert));
            }
            foreach (var key in fixedSkills) Option(key);
            list.Children.Add(count);
            foreach (var c in choices) list.Children.Add(new TextBlock { Text = $"{c.Source} · выберите {c.Count}", FontWeight = FontWeight.Bold });
            foreach (var key in allowed.Except(fixedSkills).Order()) Option(key);
            if (S.Classes.Any(c => c.Custom == null && c.Name == "Плут")) Option("Воровские инструменты");
            page.Children.Add(CardWithContent(list));
            Update();
        }

        private void Proficiencies()
        {
            foreach (var c in S.Classes)
                Note($"{c.Name} · {Equipment2014.ClassGrants(c, c == S.Classes[0]).Replace(";", ", ").TrimEnd(' ', ',')}");
            if (Equipment2014.RacialGrants(S) is { Length: > 0 } race) Note("Раса · " + race.Replace(";", ", "));
            if (S.Background is {} b) Note($"{b.Name} · {b.Tools}   {b.Languages}");
            foreach (var c in S.Classes.Where(c => Equipment2014.SubclassGrants(c).Length > 0))
                Note($"{c.Subclass} · {Equipment2014.SubclassGrants(c).Replace(";", ", ")}");
            var tools = Equipment2014.ToolChoices(S).ToList();
            foreach (var t in tools)
            {
                var other = tools.Where(x => x.Key != t.Key).Select(x => S.Get(x.Key));
                page.Children.Add(w.Field(t.Label, Choice(t.Names.Except(other).Prepend("—"), S.Get(t.Key),
                    value => S.Fields[t.Key] = value == "—" ? "" : value)));
            }
            Fields("Особые чувства", "Другие владения");
            Note("Дополнительные владения по разрешению мастера");
            var items = Equipment2014.Items.Concat(Lib.Equipment).Where(e => Equipment2014.Requirement(e).Length > 0).ToArray();
            foreach (var key in new[] { "Знание языков", "Оружие", "Доспехи", "Инструменты" })
            {
                var values = S.Get(key).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                var panel = new WrapPanel { ItemSpacing = 16, LineSpacing = 5 };
                var names = key == "Знание языков" ? SheetLanguages.Concat(values).Distinct().Order() : items.Where(e => Equipment2014.Tool(e) ? key == "Инструменты" :
                    e.Category.Contains("оружие") ? key == "Оружие" : key == "Доспехи")
                    .Select(e => e.Category.StartsWith("Особое ") && key == "Оружие"
                        ? "Особое оружие" : Equipment2014.Requirement(e))
                    .Concat(values).Distinct().Order();
                foreach (var name in names)
                {
                    var check = new CheckBox { Content = name, IsChecked = values.Contains(name) };
                    check.IsCheckedChanged += (_, _) =>
                    {
                        if (check.IsChecked == true) values.Add(name); else values.Remove(name);
                        S.Fields[key] = string.Join("; ", values);
                        Save();
                    };
                    panel.Children.Add(check);
                }
                page.Children.Add(w.Collapsible(key, panel, editHost != null && editTab == 3 && key != "Инструменты"));
            }
            foreach (var item in items.Where(e => S.Get(Equipment2014.TrainingKey(e)).Length > 0))
                Row(Btn($"{item.Name} · {S.Get(Equipment2014.TrainingKey(item))} ×", () => { S.Fields.Remove(Equipment2014.TrainingKey(item)); Refresh(); }));
        }

        private void StartingGear()
        {
            if (S.Background is not {} background) return;
            page.Children.Add(w.Card("От предыстории · " + background.Name, background.Equipment));
            foreach (var line in Equipment2014.BackgroundItems(background))
            {
                if (Equipment2014.Purse(line) != null) continue;
                var candidates = Equipment2014.StartingOptions(line).ToList();
                if (candidates.Count == 1) continue;
                if (candidates.Count == 0) { Note(line); continue; }
                var key = $"Снаряжение/{background.Id}/{line}";
                var selected = S.Get(key);
                var select = Choice(candidates.Select(g => g.Name).Prepend("—"), selected.Length == 0 ? "—" : selected, value =>
                {
                    S.Gear.RemoveAll(g => g.FromBackground == background.Id && g.OriginChoice == key);
                    S.Fields[key] = value;
                    if (candidates.Find(g => g.Name == value) is {} item)
                    {
                        AddGear(item, 1, background.Id);
                        S.Gear.Last().OriginChoice = key;
                    }
                });
                page.Children.Add(FieldRow("*,*", new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap }, select));
            }
            Note("Вещи без карточек перечислены текстом.");
        }
    }
}
