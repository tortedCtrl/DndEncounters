using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Avalonia.Styling;

namespace DndEncounters;

public partial class MainWindow : Window
{
    private bool _reverseEncounterSort = false;

    private void ShowEncounterCollection()
    {
        var page = NewPage();
        page.Children.Add(Heading("Энкаунтеры", "Сохранённые сцены и запуск боя."));
        page.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null), primary: true));
        page.Children.Add(ActionButton("⇅", () => { _reverseEncounterSort = !_reverseEncounterSort; ShowEncounterCollection(); }));
        if (_encounters.Count == 0)
            page.Children.Add(Card("Сохранённых энкаунтеров пока нет."));
        foreach (var encounter in (_reverseEncounterSort
            ? _encounters.OrderByDescending(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            : _encounters.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)))
        {
            var content = new StackPanel { Spacing = 8 };
            content.Children.Add(new TextBlock { Text = "Герои", FontWeight = FontWeight.Bold });
            foreach (var hero in encounter.Heroes)
                content.Children.Add(new TextBlock
                {
                    Text = $"{hero.Name} · хиты {hero.HitPoints?.ToString() ?? "—"} · уровень {_heroes.FirstOrDefault(item => item.Id == hero.HeroId)?.Level?.ToString() ?? "—"}"
                });

            content.Children.Add(new TextBlock
            {
                Text = "Монстры",
                FontWeight = FontWeight.Bold
            });

            foreach (var member in encounter.Monsters)
            {
                var monster = _monsters.FirstOrDefault(
                    item => item.Id == member.MonsterId);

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
                    Text = $"Опасность: {challengeRating} · опыт {FormatXp(MonsterRules.ExperienceFor(member.ChallengeRating) * Math.Max(1, count))}",
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                });

                var details = new StackPanel
                {
                    Spacing = 6,
                    Margin = new Thickness(8)
                };

                if (monster is not null)
                {
                    details.Children.Add(CreateFormattedTextBlock(MonsterDetails(monster)));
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
            buttons.Children.Add(ActionButton("Запустить бой", () => ShowCombat(encounter), primary: true));
            buttons.Children.Add(ActionButton("Удалить", () => DeleteEncounter(encounter)));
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
            page.Children.Add(expander);
        }
        page.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null), primary: true));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }

    private void DeleteEncounter(Encounter encounter)
    {
        _encounters.Remove(encounter);
        try
        {
            _store.Save("encounters.json", _encounters);
            ShowEncounterCollection();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Не удалось удалить энкаунтер: {exception.Message}", isError: true);
        }
    }
}
