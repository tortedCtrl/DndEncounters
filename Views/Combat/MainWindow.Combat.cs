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

public partial class MainWindow
{
    private bool _combatPageShown;
    private Encounter? _combatPageEncounter;
    private StackPanel? _combatPagePanel;

    /// <summary>Строит экран боя. Остальные части экрана вынесены в отдельные методы и файлы.</summary>
    private void ShowCombat(Encounter encounter, bool scrollToActive = false)
    {
        // Перестраиваем ли мы уже открытый бой (тогда страница и прокрутка сохраняются).
        var wasCombatPage = _combatPageShown && ReferenceEquals(_combatPageEncounter, encounter);

        _sheetBattle = null;
        if (!ReferenceEquals(_tabState,encounter.Combat) || encounter.Combat == null)
        {
            _sheetTabs.Clear();
            _battleTabs.Clear();
            _expanded.Clear();
            _targets.Clear();
            _hits.Clear();
        }
        var startChanged = PrepareCombat(encounter);
        var combat = encounter.ActiveCombat;
        var captured = _library.CaptureParticipants(combat);
        var needsSave = startChanged || captured || _store.HasPendingSnapshots;
        var participants = Combatants(combat);
        _tabState = combat;
        foreach (var m in combat.Heroes)
        {
            if (m.BattleHero == null && _heroes.Find(h => h.Id == m.HeroId && h.Sheet != null) is {} template)
            {
                m.BattleHero = template.CopyForEditing();
                m.BattleHero.ImagePath = m.ImagePath;
                m.BattleHero.Name = m.Name;
                needsSave = true;
            }
            SyncToSheet(m);
        }
        if (startChanged) BeginCombatTurn(combat);
        _battleTabs.RemoveAll(m => !participants.Contains(m));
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
            Text = $"Раунд {combat.Round}  ·  ход {Math.Min(combat.CurrentTurn + 1, participants.Count)}",
            FontSize = 24,
            FontWeight = FontWeight.Bold,
            Foreground = ThemeBrush("RoundBrush"),
            Margin = new Thickness(0, 2, 0, 0)
        });
        if (!reusedPage)
        {
            var scroll = (Control)page.Tag!;
            _fixedCombat = new StackPanel { Margin = new Thickness(18,6), Spacing = 5 };
            DockPanel.SetDock(_fixedCombat,Dock.Top);
            page.Tag = new DockPanel { Children = { _fixedCombat, scroll } };
        }
        _fixedCombat.Children.Clear();
        _fixedCombat.Children.Add(combatHeading);
        page.Children.Add(BattleTabs(encounter,null));
        if (participants.Count == 0)
        {
            RebuildCombatSidePanels(encounter);
            SidePanelOverlay.IsVisible = _combatPageShown = true;
            _combatPageEncounter = encounter;
            page.Children.Add(Card("В бою нет участников."));
            page.Children.Add(ResetCombatButton(encounter));
            if (!reusedPage)
                SetPage(page);
            if (needsSave)
                SaveCombat(encounter);
            return;
        }
        _fixedCombat.Children.Add(BuildCombatToolbar(encounter));

        page.Children.Add(BuildCombatExperienceLabel(combat));
        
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
            var isCurrent = index == combat.CurrentTurn;
            var participantCard = BuildParticipantCard(encounter, member, isCurrent);

            // Запоминаем карточку участника, чей сейчас ход.
            if (isCurrent)
            {
                currentParticipantCard = participantCard;
            }

            participantsPanel.Children.Add(participantCard);

        }

        RebuildCombatSidePanels(encounter);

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

        if (needsSave)
            SaveCombat(encounter);

    }

    private void BeginCombatTurn(CombatState combat)
    {
        _hits.Clear();
        if (Combatants(combat).ElementAtOrDefault(combat.CurrentTurn) is not {} active) return;
        var checks = CombatConditions.StartTurn(active,_store.Automation);
        if (checks.Count > 0) BattleNotice(active.Name + "\n" + string.Join("\n",checks));
    }

    private Button NextTurnButton(Encounter encounter) =>
        ActionButton("Следующий ход", () =>
        {
            AdvanceTurn(encounter.ActiveCombat);
            BeginCombatTurn(encounter.ActiveCombat);
            SaveCombat(encounter);
            ShowCombat(encounter, scrollToActive: true);
        }, primary: true);

    /// <summary>Кнопки управления боем: бросок хитов, инициатива, следующий ход.</summary>
    private WrapPanel BuildCombatToolbar(Encounter encounter)
    {
        var combatButtons = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = 8,
            LineSpacing = 8
        };

        combatButtons.Children.Add(ActionButton("🎲 Бросить хиты всем", () =>
        {
            foreach (var monsterMember in encounter.ActiveCombat.Monsters)
            {
                var monster = monsterMember.Snapshot?.Monster;
                if (monster is not null)
                    CombatHealth.RollHitPoints(monsterMember, monster);
            }

            SaveCombat(encounter);
            ShowCombat(encounter);
        }));

        combatButtons.Children.Add(ActionButton("🎲 Перебросить инициативу", () => {
            RollInitiative(encounter.ActiveCombat);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }, primary: true));

        combatButtons.Children.Add(NextTurnButton(encounter));
        combatButtons.Children.Add(ResetCombatButton(encounter));
        return combatButtons;
    }

    private Button ResetCombatButton(Encounter encounter) => ActionButton("Сбросить бой", async () =>
    {
        var dialog = new AppDialog()
        {
            Title = "Сброс боя",
            Width = 460,
            Height = double.NaN,
            CanResize = false,

        };
        var body = new StackPanel { Margin = new Thickness(20), Spacing = 16 };
        body.Children.Add(new TextBlock
        {
            Text = $"Сбросить бой «{encounter.Name}»?\n\nТекущий раунд, хиты, инициатива и изменения состава в бою будут потеряны. Останется последний сохранённый состав из редактора.",
            TextWrapping = TextWrapping.Wrap
        });
        var error = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap };
        body.Children.Add(error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10 };
        var cancel = new Button { Content = "Отмена", IsCancel = true };
        var reset = new Button { Content = "Сбросить бой", Foreground = Brushes.White, Background = Brushes.Firebrick };
        cancel.Click += (_, _) => dialog.Close(false);
        reset.Click += (_, _) =>
        {
            try { _library.ResetCombat(encounter); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                error.Text = $"Не удалось сохранить сброс. Состояние боя восстановлено в памяти. {ex.Message}";
                error.IsVisible = true;
                return;
            }
            dialog.Close(true);
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(reset);
        body.Children.Add(buttons);
        dialog.Content = body;
        if (await dialog.ShowDialog<bool>(this))
            ShowEncounterCollection();
    });

    /// <summary>Подпись с опытом за энкаунтер.</summary>
    private TextBlock BuildCombatExperienceLabel(CombatState combat)
    {
        var combatXp = MonsterRules.MonsterExperience(combat.Monsters);
        var combatPartySize = MonsterRules.PartySize(combat.Heroes);
        return new TextBlock
        {
            Text = $"Опыт за энкаунтер: {FormatXp(combatXp)} · по {FormatXp(MonsterRules.ExperiencePerHero(combatXp, combatPartySize))} на героя",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = ThemeBrush("SummaryBrush")
        };
    }

    private bool SaveCombat(Encounter encounter)
    {
        try
        {
            _store.Save("encounters.json", _encounters, encounter.Id);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowToast(new TextBlock { Text = $"Не удалось сохранить состояние боя: {exception.Message}" });
            return false;
        }
    }
}
