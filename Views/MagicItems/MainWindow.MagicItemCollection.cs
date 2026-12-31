using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private readonly SortState _magicItemSort = new();
    private readonly SortState _equipmentSort = new();

    private void ShowMagicItemLibrary()
    {
        var page = NewPage();
        var cards = MagicItems2014.Cards;
        page.Children.Add(Heading("Магические предметы · D&D 2014", $"Предметов в библиотеке · {cards.Count}"));
        var fields = MagicItemFields(cards);
        fields.Text("Источник", m => m.Source ?? "", pickerLabel:"Все источники");
        AddCollection(page,fields,new(),(item,_) =>
        {
            var row = new Expander
            {
                Header = new TextBlock { Text = $"{item.Name} · {item.Header}", TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
            };
            row.Expanding += (_,_) => row.Content ??= CreateFormattedTextBlock(Equipment2014.Description(item));
            return row;
        }, () => Card("Предметы не найдены","Измените запрос или сбросьте фильтры."),batchSize:60);
        SetPage(page,ScreenLevel.Catalog);
    }

    private void ShowEquipmentLibrary()
    {
        var page = NewPage();
        page.Children.Add(Heading("Снаряжение · D&D 2014", "dnd.su · Предметы добавляются на шаге «Снаряжение» в редакторе персонажа."));
        AddCollection(page, EquipmentFields(Equipment2014.Items), new(),
            (item, _) => ItemCard(item, false, "снаряжение", null, null, null),
            () => Card("Предметы не найдены", "Измените запрос или сбросьте фильтры."), spacing: 10);
        SetPage(page, ScreenLevel.Catalog);
    }

    private void ShowEquipmentCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция снаряжения", "Homebrew · Оружие, доспехи, инструменты и предметы для приключений."));
        AddCollection(page, EquipmentFields(_library.Equipment), _equipmentSort,
            (item, refresh) => ItemCard(item, item.Id == selected, "снаряжение",
                () => ShowEquipmentEditor(item), () => _library.DeleteEquipment(item), refresh),
            () => _library.Equipment.Count == 0
                ? Card("Коллекция пока пуста", "Создайте первый предмет снаряжения.")
                : Card("Предметы не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать снаряжение", () => ShowEquipmentEditor(null), primary: true), spacing: 10);
        SetPage(page, ScreenLevel.Catalog);
    }

    private void ShowMagicItemCollection(Guid? selected = null)
    {
        var page = NewPage();
        page.Children.Add(Heading("Коллекция магических предметов", "Homebrew · Раскройте карточку, чтобы посмотреть свойства или изменить предмет."));
        AddCollection(page, MagicItemFields(_library.MagicItems), _magicItemSort,
            (item, refresh) => ItemCard(item, item.Id == selected, "магический предмет",
                () => ShowMagicItemEditor(item), () => _library.DeleteMagicItem(item), refresh),
            () => _library.MagicItems.Count == 0
                ? Card("Коллекция пока пуста", "Создайте первый магический предмет.")
                : Card("Предметы не найдены", "Измените запрос или сбросьте фильтры."),
            ActionButton("Создать предмет", () => ShowMagicItemEditor(null), primary: true), spacing: 10);
        SetPage(page, ScreenLevel.Catalog);
    }

    private Control ItemCard(HomebrewItem item, bool expanded, string entity, Action? edit, Action? remove, Action? refresh)
    {
        var (summary, details) = ItemContent(item);
        if (edit == null || remove == null || refresh == null)
            return new Expander { Header = summary, Content = details, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        return HomebrewCard(summary, details, expanded, entity, edit, remove, refresh);
    }

    private (StackPanel Summary, StackPanel Details) ItemContent(HomebrewItem item, bool showImage = true)
    {
        var summary = new StackPanel { Spacing = 4 };
        summary.Children.Add(new SelectableTextBlock { Text = item.Name, FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var tags = new List<string> { item.Category };
        if (!string.IsNullOrWhiteSpace(item.Rarity)) tags.Add(item.Rarity);
        if (item.RequiresAttunement) tags.Add("Требуется настройка");
        if (item.MaxCharges.HasValue) tags.Add($"Заряды · {item.MaxCharges}");
        summary.Children.Add(new SelectableTextBlock { Text = string.Join(" · ", tags), Foreground = ThemeBrush("SummaryBrush"), TextWrapping = TextWrapping.Wrap });
        var details = new StackPanel { Spacing = 10 };
        if (showImage && !string.IsNullOrWhiteSpace(item.ImagePath))
            details.Children.Add(BuildImageGrid([item.ImagePath], height: 170));
        void Add(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                details.Children.Add(new SelectableTextBlock { Text = $"{label} · {value}", TextWrapping = TextWrapping.Wrap });
        }
        Add("Базовый предмет", item.BaseItem);
        Add("Вес", item.Weight);
        Add("Стоимость", item.Price);
        if (item is HomebrewEquipment gear)
        {
            Add("Владение", Equipment2014.Requirement(gear) is { Length: > 0 } need ? need : "Не требуется");
            Add("Источник", gear.Source);
            Add("Свойства", gear.Properties);
            Add("Дистанция", gear.Range);
            Add("Вместимость", gear.Capacity);
            Add("Класс доспеха", gear.ArmorClass);
        }
        if (item.RequiresAttunement) Add("Условия настройки", item.AttunementCondition);
        Add("Активация", item.Activation);
        Add("Восстановление зарядов", item.Recharge);
        if (item is HomebrewMagicItem magic)
        {
            if (magic.ChargeLifetimeSeconds > 0) Add("Срок заряда",$"{magic.ChargeLifetimeSeconds} сек.");
            foreach (var power in magic.Powers)
            {
                var caption = ArtifactRules.Caption(power);
                if (power.Legendary) Add("Действие",caption);
                else details.Children.Add(Collapsible(caption,new SelectableTextBlock
                    { Text=ArtifactRules.Table(power), TextWrapping=TextWrapping.Wrap },false));
            }
        }
        if (item.Spells.Count > 0)
        {
            details.Children.Add(new SelectableTextBlock { Text = "Заклинания за заряды", FontWeight = FontWeight.SemiBold });
            foreach (var entry in item.Spells)
                details.Children.Add(SpellLink(entry.Spell, $" · {SpellLevel(entry.Spell.Level)} · расход {entry.Cost}"));
        }
        var description = Equipment2014.Description(item);
        if (!string.IsNullOrWhiteSpace(description)) details.Children.Add(CreateFormattedTextBlock(description));
        return (summary, details);
    }
}
