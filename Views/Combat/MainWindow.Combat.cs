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
    private bool _combatPageShown;
    private Encounter? _combatPageEncounter;
    private StackPanel? _combatPagePanel;

    /// <summary>Строит экран боя. Остальные части экрана вынесены в отдельные методы и файлы.</summary>
    private void ShowCombat(Encounter encounter, bool scrollToActive = false)
    {
        // Перестраиваем ли мы уже открытый бой (тогда страница и прокрутка сохраняются).
        var wasCombatPage = _combatPageShown && ReferenceEquals(_combatPageEncounter, encounter);

        var startChanged = PrepareCombat(encounter);

        StackPanel page;
        var reusedPage = wasCombatPage && _combatPagePanel is not null;
        if (reusedPage)
        {
            // Та же страница и тот же ScrollViewer: содержимое заменяется на месте, поэтому прокрутка не меняется.
            page = _combatPagePanel!;
            page.Children.Clear();
            _status = null;
        }
        else
        {
            page = NewPage();
        }
        _combatPagePanel = page;
        var combatHeading = Heading(encounter.Name, "");
        combatHeading.Children.RemoveAt(1);
        combatHeading.Children.Add(new TextBlock
        {
            Text = $"Раунд {encounter.Round}  ·  ход {Math.Min(encounter.CurrentTurn + 1, Combatants(encounter).Count)}",
            FontSize = 24,
            FontWeight = FontWeight.Bold,
            Foreground = Brush.Parse(_isLightTheme ? "#111111" : "#FFFFFF"),
            Margin = new Thickness(0, 2, 0, 0)
        });
        page.Children.Add(combatHeading);
        var participants = Combatants(encounter);
        if (participants.Count == 0)
        {
            page.Children.Add(Card("В бою нет участников."));
            if (!reusedPage)
                SetPage(page);
            if (startChanged)
                SaveCombat(encounter);
            return;
        }
        if (encounter.CurrentTurn >= participants.Count)
            encounter.CurrentTurn = 0;

        page.Children.Add(BuildCombatToolbar(encounter));

        page.Children.Add(BuildCombatExperienceLabel(encounter));
        
        // Контейнер, в котором будут располагаться участники боя.
        var participantsPanel = new StackPanel
        {
            Spacing = 8
        };

        // Список участников лежит прямо на странице (отдельной прокрутки нет).
        page.Children.Add(participantsPanel);

        // Запоминаем карточку активного участника.
        Avalonia.Controls.Control? currentParticipantCard = null;

        for (var index = 0; index < participants.Count; index++)
        {
            var member = participants[index];
            var isCurrent = index == encounter.CurrentTurn;
            var participantCard = BuildParticipantCard(encounter, member, isCurrent);

            // Запоминаем карточку участника, чей сейчас ход.
            if (isCurrent)
            {
                currentParticipantCard = participantCard;
            }

            participantsPanel.Children.Add(participantCard);

        }

        RebuildCombatSidePanels(encounter);
        page.Children.Add(ActionButton("К списку энкаунтеров", ShowEncounterCollection));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);

        if (!reusedPage)
            SetPage(page);

        SidePanelOverlay.IsVisible = true;
        _combatPageShown = true;
        _combatPageEncounter = encounter;

        // Прокрутка к активному участнику — только при смене хода и при входе в бой.
        // Во всех остальных случаях страница не перестраивается заново и остаётся на месте.
        if ((scrollToActive || !wasCombatPage) && currentParticipantCard != null)
        {
            var activeCard = currentParticipantCard;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                activeCard.BringIntoView();
            }, Avalonia.Threading.DispatcherPriority.Background);
        }

        if (startChanged)
            SaveCombat(encounter);

    }

    /// <summary>Подготавливает бой к запуску (разворачивает группы монстров, бросает инициативу). Возвращает true, если бой только что начат.</summary>
    private bool PrepareCombat(Encounter encounter)
    {
        var startChanged = false;
        if (!encounter.CombatStarted)
        {
            encounter.Heroes = encounter.Heroes.Select(CloneMember).ToList();
            encounter.Monsters = encounter.Monsters
                .SelectMany(member => Enumerable.Range(0, Math.Max(1, member.Count))
                    .Select(_ =>
                    {
                        var instance = CloneMember(member);
                        instance.Id = Guid.NewGuid();
                        instance.Count = 1;
                        return instance;
                    }))
                .ToList();

            // Нумеруем все экземпляры одним общим списком.
            var monsterCounters = new Dictionary<string, int>(
                StringComparer.CurrentCultureIgnoreCase);

            foreach (var monster in encounter.Monsters)
            {
                // Имя должно быть исходным, без номера экземпляра.
                var baseName = monster.Name;

                monsterCounters.TryGetValue(baseName, out var number);
                number++;
                monsterCounters[baseName] = number;

                monster.Name = $"{baseName} {number}";
            }
            RollInitiative(encounter);
            encounter.CombatStarted = true;
            encounter.Round = 1;
            encounter.CurrentTurn = 0;
            startChanged = true;
        }
        else
            SortTurns(encounter);
        return startChanged;
    }

    /// <summary>Кнопки управления боем: бросок хитов, инициатива, следующий ход.</summary>
    private StackPanel BuildCombatToolbar(Encounter encounter)
    {
        var combatButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };

        combatButtons.Children.Add(ActionButton("🎲 Бросить хиты всем", () =>
        {
            foreach (var monsterMember in encounter.Monsters)
            {
                // Находим исходного монстра в коллекции
                var monster = _monsters.FirstOrDefault(m => m.Id == monsterMember.MonsterId);

                if (monster == null)
                    continue;

                var count = Math.Max(0, monster.HitDiceCount ?? 0);
                var sides = ParseDieSides(monster.HitDie);
                var modifier = monster.HitPointModifier ?? 0;

                var rolled = Enumerable.Range(0, count)
                    .Sum(_ => Random.Shared.Next(1, sides + 1)) + modifier;

                var hp = Math.Max(1, rolled);

                monsterMember.HitPoints = hp;
                monsterMember.MaxHitPoints = hp;
            }

            SaveCombat(encounter);
            ShowCombat(encounter);
        }));

        combatButtons.Children.Add(ActionButton("🎲 Перебросить инициативу", () => {
            RollInitiative(encounter);
            encounter.CurrentTurn = 0;
            SaveCombat(encounter);
            ShowCombat(encounter);
        }, primary: true));

        combatButtons.Children.Add(ActionButton("Следующий ход", () =>
        {
            if (encounter.CurrentTurn + 1 >= Combatants(encounter).Count)
            {
                encounter.CurrentTurn = 0;
                encounter.Round++;
            }
            else
            {
                encounter.CurrentTurn++;
            }

            SaveCombat(encounter);
            ShowCombat(encounter, scrollToActive: true);
        }, primary: true));

        return combatButtons;
    }

    /// <summary>Подпись с опытом за энкаунтер.</summary>
    private TextBlock BuildCombatExperienceLabel(Encounter encounter)
    {
        var combatXp = MonsterRules.MonsterExperience(encounter.Monsters);
        var combatPartySize = MonsterRules.PartySize(encounter.Heroes);
        return new TextBlock
        {
            Text = $"Опыт за энкаунтер: {FormatXp(combatXp)} · по {FormatXp(MonsterRules.ExperiencePerHero(combatXp, combatPartySize))} на героя",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse(_isLightTheme ? "#676B74" : "#C69A53")
        };
    }

    private void SaveCombat(Encounter encounter)
    {
        try
        {
            _store.Save("encounters.json", _encounters);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Не удалось сохранить состояние боя: {exception.Message}", isError: true);
        }
    }
}
