using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private void ShowEncounterCollection()
    {
        var page = NewPage();
        page.Children.Add(Heading("Энкаунтеры", "Здесь показан подготовленный состав. Текущее состояние участников видно в самом бою."));
        page.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null), primary: true));
        AddCollection(page, EncounterFields(_encounters), _encounterSort, BuildEncounterCollectionCard,
            () => _encounters.Count == 0
                ? Card("Сохранённых энкаунтеров пока нет.")
                : Card("Энкаунтеры не найдены", "Измените поиск или сбросьте фильтры."), spacing: 20);
        page.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null), primary: true));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page, ScreenLevel.Catalog);
    }

    private Control BuildEncounterCollectionCard(Encounter encounter, Action refresh)
    {
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock { Text = "Герои", FontWeight = FontWeight.Bold });
        foreach (var hero in encounter.Heroes)
            content.Children.Add(new TextBlock
            {
                Text = $"{hero.Name} · хиты {hero.HitPoints?.ToString() ?? "—"} · уровень {HeroLevel(hero)?.ToString() ?? "—"}"
            });

        content.Children.Add(new TextBlock
        {
            Text = "Монстры",
            FontWeight = FontWeight.Bold
        });

        foreach (var member in encounter.Monsters)
        {
            var monster = member.Snapshot is { } snapshot
                ? snapshot.Monster
                : _monsters.FirstOrDefault(item => item.Id == member.MonsterId);

            var monsterName = member.Name;
            var count = member.Count;
            var challengeRating = member.ChallengeRating ?? "—";

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12
            };

            header.Children.Add(new TextBlock
            {
                Text = monsterName,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            });

            header.Children.Add(new TextBlock
            {
                Text = $"Количество: {count}",
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            });

            header.Children.Add(new TextBlock
            {
                Text = $"Опасность: {challengeRating} · опыт {FormatXp(MonsterRules.MonsterExperience(member))}",
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            });

            var details = new StackPanel
            {
                Spacing = 6,
                Margin = new Thickness(8)
            };

            if (monster is not null)
            {
                details.Children.Add(MonsterDetailsView(monster));
            }
            else
            {
                details.Children.Add(new TextBlock
                {
                    Text = "Подробная информация о монстре недоступна."
                });
            }

            var monsterExpander = new Expander
            {
                Header = header,
                Content = details,
                Padding = new Thickness(10),
                Margin = new Thickness(0, 2, 0, 2)
            };

            monsterExpander.Classes.Add("dynamic-card");
            monsterExpander.BorderThickness = new Thickness(1);

            content.Children.Add(monsterExpander);
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(ActionButton("Редактировать", () => ShowEncounterEditor(encounter)));
        buttons.Children.Add(ActionButton(encounter.Combat is null ? "Запустить бой" : "Продолжить бой", () => ShowCombat(encounter), primary: true));
        if (encounter.Combat is not null)
            buttons.Children.Add(ResetCombatButton(encounter));
        buttons.Children.Add(ActionButton("Удалить", () => DeleteEncounter(encounter, refresh)));
        content.Children.Add(buttons);
        // Краткая сводка видна у свёрнутого энкаунтера.
        var partySize = MonsterRules.PartySize(encounter.Heroes);
        var monsterTotal = encounter.Monsters.Sum(item => Math.Max(1, item.Count));
        var summaryDifficulty = MonsterRules.CalculateDifficulty(encounter.Monsters, PartyLevels(encounter.Heroes));
        var summaryXp = MonsterRules.MonsterExperience(encounter.Monsters);
        var headerPanel = new StackPanel { Spacing = 3 };
        headerPanel.Children.Add(new TextBlock { Text = encounter.Name, FontWeight = FontWeight.SemiBold, FontSize = 16 });
        headerPanel.Children.Add(new TextBlock
        {
            Text = $"Героев: {partySize} · Монстров: {monsterTotal} · Сложность: {summaryDifficulty?.Label ?? "—"} · " +
                   $"Опыт: {FormatXp(summaryXp)} (по {FormatXp(MonsterRules.ExperiencePerHero(summaryXp, partySize))} на героя)",
            FontSize = 12,
            Foreground = MutedBrushValue,
            TextWrapping = TextWrapping.Wrap
        });
        var expander = new Expander { Header = headerPanel, Content = content, Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 8) };
        expander.Classes.Add("dynamic-card");
        expander.BorderThickness = new Thickness(1);
        return expander;
    }

    private void DeleteEncounter(Encounter encounter, Action refresh)
    {
        try
        {
            _store.Save("encounters.json", _encounters.Where(item => item != encounter).ToList(), encounter.Id);
            _encounters.Remove(encounter);
            refresh();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Не удалось удалить энкаунтер: {exception.Message}", isError: true);
        }
    }
}
