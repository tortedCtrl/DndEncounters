using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private readonly SortState _classSort = new();
    private readonly SortState _subclassSort = new();

    private void ShowClassCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция классов", "Homebrew · D&D 2014 · Раскройте класс, чтобы посмотреть развитие и подклассы."));
        AddCollection(page, ClassFields(_library.Classes), _classSort,
            (item, refresh) => ClassCard(item, item.Id == selected, refresh),
            () => Card(_library.Classes.Count == 0 ? "Создайте первый класс" : "Классы не найдены"),
            ActionButton("Создать класс", () => ShowClassEditor(null), true));
        SetPage(page, ScreenLevel.Catalog);
    }

    private void ShowSubclassCollection(bool chooseParent)
    {
        var page = NewPage();
        if (chooseParent)
        {
            page.Children.Add(Heading("Создать подкласс", "Выберите класс. Подкласс сохранится в его карточке."));
            AddCollection(page, ClassFields(_library.Classes), _classSort,
                (c, _) => ActionButton($"{c.Name} · {c.Profile} · к{c.EffectiveDie}  {c.Source}", () => ShowClassEditor(c, true)),
                () => Card(_library.Classes.Count == 0 ? "Сначала создайте класс" : "Классы не найдены"),
                ActionButton("Создать класс", () => ShowClassEditor(null, true), true));
        }
        else
        {
            page.Children.Add(Heading("Подклассы", "Homebrew · D&D 2014 · Править и убирать подклассы можно в конструкторе класса."));
            AddCollection(page, SubclassFields(_library.Classes), _subclassSort, (x, _) => SubclassCard(x.Owner, x.Sub),
                () => Card("Подклассы не найдены"), ActionButton("Создать подкласс", () => ShowSubclassCollection(true), true));
        }
        SetPage(page, ScreenLevel.Catalog);
    }

    private Control ClassCard(HomebrewClass item, bool expanded, Action refresh)
    {
        var summary = new StackPanel { Spacing = 5 };
        summary.Children.Add(new TextBlock { Text = item.Name, FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var tags = EditorNote();
        tags.Text = $"{item.Profile} · к{item.EffectiveDie} · {MagicLabels[(int)item.EffectiveMagic]} · Подклассов — {item.Subclasses.Count}";
        summary.Children.Add(tags);
        var details = new StackPanel { Spacing = 10 };
        var body = new StackPanel { Spacing = 10 };
        details.Children.Add(body);
        var card = (Expander)HomebrewCard(summary, details, expanded, "класс", () => ShowClassEditor(item),
            () => _library.DeleteClass(item), refresh);
        void Fill()
        {
            if (body.Children.Count > 0) return;
            ClassDetails(body,item,false);
            body.Children.Add(ActionButton("+ Добавить подкласс", () => ShowClassEditor(item, true)));
        }
        if (expanded) Fill();
        card.Expanding += (_, _) => Fill();
        return card;
    }

    private void ClassDetails(StackPanel body,HomebrewClass item,bool readOnly)
    {
        void Add(string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) body.Children.Add(LabeledDescription(label, value));
        }
        Add("Источник", item.Source);
        body.Children.Add(CreateFormattedTextBlock(item.Description));
        Add("Основные характеристики", item.Abilities);
        Add("Спасброски", item.Saves);
        Add("Доспехи", item.Armor);
        Add("Оружие", item.Weapons);
        Add("Инструменты", item.Tools);
        Add("Навыки", item.Skills);
        Add("Снаряжение", item.Equipment);
        Add("Характеристика магии", item.CastingAbility);
        Add("Использование заклинаний", item.Spellcasting);
        Add("Мультиклассирование", item.Multiclass);
        AddProgression(body, item.Levels, item.EffectiveMagic);
        Add("Подклассы", item.SubclassTitle);
        foreach (var sub in item.Subclasses) body.Children.Add(SubclassCard(item, sub,readOnly));
    }

    private Control SubclassCard(HomebrewClass owner, HomebrewSubclass sub,bool readOnly=false)
    {
        var details = new StackPanel { Spacing = 10 };
        var card = new Expander
        {
            Header = new TextBlock { Text = $"{owner.Name} · {sub.Name}", TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold },
            Content = details, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        card.Expanding += (_, _) =>
        {
            if (details.Children.Count > 0) return;
            if (!string.IsNullOrWhiteSpace(sub.Source)) details.Children.Add(CreateFormattedTextBlock(sub.Source));
            details.Children.Add(CreateFormattedTextBlock(sub.Description));
            AddProgression(details, sub.Levels, sub.Magic ?? owner.EffectiveMagic);
            if (!readOnly) details.Children.Add(ActionButton("Редактировать подкласс", () => ShowClassEditor(owner, focusSubclass: sub.Id)));
        };
        return card;
    }

    private void AddProgression(StackPanel body, ClassLevel[] levels, ClassMagic magic)
    {
        body.Children.Add(Collapsible($"Развитие · {MagicLabels[(int)magic]} · Ячейки 1–9", ProgressionTable(levels, magic), false));
        for (var i = 0; i < levels.Length; i++)
        {
            var level = levels[i];
            if (string.IsNullOrWhiteSpace(level.Description) && string.IsNullOrWhiteSpace(level.Features)) continue;
            body.Children.Add(CreateFormattedTextBlock($"**{i + 1}-й уровень**  {level.Features}\n{level.Description}".TrimEnd()));
        }
    }
}
