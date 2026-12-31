using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Button SpellLink(MonsterSpell spell, string ending)
    {
        var caption = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
        caption.Inlines!.Add(new Run
        {
            Text = spell.Name + (spell.Marked ? "*" : ""), FontStyle = FontStyle.Italic, TextDecorations = TextDecorations.Underline
        });
        caption.Inlines.Add(new Run { Text = ending });
        var link = new Button
        {
            Content = caption, Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, FontWeight = FontWeight.Normal, MinHeight = 0,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(link, $"Открыть заклинание «{spell.Name}»");
        link.Click += (_, _) => ShowSpellDetails(spell,Actor(link));
        return link;
    }

    private void AddSpellPicker(StackPanel picker, Dictionary<Guid, MonsterSpell> selected, Action refresh, SortState sort, bool canCreate = false)
    {
        CheckBox Option(MonsterSpell spell, string label)
        {
            var check = new CheckBox
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                IsChecked = selected.ContainsKey(spell.Id)
            };
            check.IsCheckedChanged += (_, _) =>
            {
                if (check.IsChecked == true) selected[spell.Id] = spell;
                else selected.Remove(spell.Id);
                refresh();
            };
            return check;
        }

        var spells = _library.AllSpells.ToList();
        var ids = spells.Select(s => s.Id).ToHashSet();
        foreach (var saved in selected.Values.Where(s => !ids.Contains(s.Id)))
            picker.Children.Add(Option(saved, $"{saved.Name} · {SpellLevel(saved.Level)} · Нет в библиотеке"));
        if (spells.Count == 0)
        {
            picker.Children.Add(Card("Библиотека пуста", canCreate ? "Нажмите «Создать заклинание», чтобы добавить первое заклинание." : "Сначала создайте заклинание в коллекции заклинаний."));
            return;
        }

        AddCollection(picker, SpellFields(spells), sort, (spell, _) =>
        {
            var entry = new MonsterSpell(spell.Id, spell.Name, spell.Level);
            var label = $"{spell.Name} · {SpellLevel(spell.Level)} · {spell.School}";
            var check = Option(entry, label);
            if (selected.TryGetValue(spell.Id, out var saved) && saved != entry)
            {
                var text = (TextBlock)check.Content!;
                text.Text += $" · Сохранено «{saved.Name}» ({SpellLevel(saved.Level)}). Выберите заново для обновления.";
                check.IsCheckedChanged += (_, _) => text.Text = label;
            }
            ToolTip.SetTip(check, spell.DisplayDescription());
            return check;
        }, () => Card("Заклинания не найдены", "Измените запрос или сбросьте фильтры."), spacing: 2, maxListHeight: 280);
    }
}
