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
    /// <summary>Пересобирает содержимое боковых панелей боя («Герои» и «Монстры»).</summary>
    private void RebuildCombatSidePanels(Encounter encounter)
    {
        var state = encounter.ActiveCombat;
        _teams.Children.Clear();
        _teams.Children.Add(ActionButton($"+ Команда {state.TeamCount+1}", () =>
        {
            state.TeamCount++;
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        foreach (var m in Combatants(state).OrderBy(m => m.Team))
            _teams.Children.Add(FieldRow("*,Auto",new TextBlock { Text = m.Name },TeamButton(encounter,m)));
        ComboBox Picker(int team)
        {
            var box = Select(Enumerable.Range(1,state.TeamCount).Select(i => $"Команда {i}"),"Команда");
            box.SelectedIndex = team - 1;
            return box;
        }
        _heroTeam = Picker(_sideOpen == "heroes" && _heroTeam != null ? _heroTeam.SelectedIndex+1 : 1);
        _monsterTeam = Picker(_sideOpen == "monsters" && _monsterTeam != null ? _monsterTeam.SelectedIndex+1 : 2);
        _sideHeroPanel.Children.Clear();
        _sideHeroPanel.Children.Add(_heroTeam);
        _sideMonsterPanel.Children.Clear();
        _sideMonsterPanel.Children.Add(_monsterTeam);
        _sideStatus = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        _sideStatus2 = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        _sideHeroPanel.Children.Add(_sideStatus);
        _sideMonsterPanel.Children.Add(_sideStatus2);
        _sideHeroPanel.Children.Add(BuildCombatHeroCollectionSection(encounter));
        _sideHeroPanel.Children.Add(BuildManualHeroSection(encounter));
        _sideMonsterPanel.Children.Add(BuildCombatMonsterSection(encounter));
    }

    private void AddToCombat(Encounter encounter, EncounterMember member, Monster? monster = null, int? heroLevel = null)
    {
        member.Team = (monster == null ? _heroTeam : _monsterTeam).SelectedIndex + 1;
        if (!AddCombatant(encounter.ActiveCombat, member, monster, heroLevel))
        {
            ShowStatus("Этот герой уже добавлен в бой.");
            return;
        }
        SaveCombat(encounter);
        ShowCombat(encounter);
    }

    /// <summary>Блок «Герои из коллекции»: добавление героя в бой без удаления из коллекции.</summary>
    private Border BuildCombatHeroCollectionSection(Encounter encounter)
    {
        var combatSavedHeroes = new StackPanel { Spacing = 4 };
        var filters = new CollectionFilters<Hero>(this, HeroFields(_heroes), _combatHeroSort);
        void RefreshCombatHeroList()
        {
            combatSavedHeroes.Children.Clear();
            foreach (var hero in filters.Results())
            {
                var heroRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
                var heroBitmap = TryLoadBitmap(hero.ImagePath);
                if (heroBitmap is not null)
                {
                    var heroImage = new Image { Source = heroBitmap, Width = 48, Height = 48, Stretch = Stretch.UniformToFill };
                    Grid.SetColumn(heroImage, 0);
                    heroRow.Children.Add(heroImage);
                }
                var heroText = new TextBlock
                {
                    Text = $"{hero.Name} · ур. {hero.Level?.ToString() ?? "—"} · макс. хиты {hero.MaxHitPoints?.ToString() ?? "—"} · инициатива {FormatModifier(hero.InitiativeBonus)}",
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetColumn(heroText, 1);
                heroRow.Children.Add(heroText);
                var heroAdd = ActionButton("Добавить", () =>
                {
                    AddToCombat(encounter, EncounterMember.FromHero(hero), heroLevel: hero.Level);
                }, primary: true);
                Grid.SetColumn(heroAdd, 2);
                heroRow.Children.Add(heroAdd);
                combatSavedHeroes.Children.Add(heroRow);
            }
        }
        var addHeroSection = Section("Герои из коллекции", "Добавление героя в бой без удаления из коллекции.");
        var addHeroSectionBody = (StackPanel)addHeroSection.Child!;
        addHeroSectionBody.Children.Add(filters.BuildPicker(RefreshCombatHeroList, compact: true));
        addHeroSectionBody.Children.Add(combatSavedHeroes);
        RefreshCombatHeroList();
        return addHeroSection;
    }

    /// <summary>Блок «Добавить героя вручную».</summary>
    private Border BuildManualHeroSection(Encounter encounter)
    {
        var addHeroBody = new StackPanel { Spacing = 8 };
        var combatHeroSelector = Select(new[] { "Создать нового" }.Concat(_heroes.Select(hero => hero.Name)), "Выберите героя");
        combatHeroSelector.SelectedIndex = 0;
        var newHeroName = Input("Имя героя");
        var newHeroHp = Input("Макс. хиты");
        var newHeroLevel = Input("Уровень");
        var newHeroInitiative = Input("Бонус инициативы");
        var newHeroImagePath = "";
        var newHeroImagePreview = new Image { Width = 90, Height = 90, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        var newHeroImageStatus = new TextBlock { Text = "Изображение не выбрано", VerticalAlignment = VerticalAlignment.Center };
        void SetNewHeroImage(string path)
        {
            newHeroImagePath = path ?? "";
            newHeroImagePreview.Source = TryLoadBitmap(newHeroImagePath);
            newHeroImageStatus.Text = string.IsNullOrWhiteSpace(newHeroImagePath) ? "Изображение не выбрано" : Path.GetFileName(newHeroImagePath);
        }
        combatHeroSelector.SelectionChanged += (_, _) =>
        {
            var selectedIndex = combatHeroSelector.SelectedIndex;
            var selectedHero = selectedIndex > 0 && selectedIndex <= _heroes.Count
                ? _heroes[selectedIndex - 1] : null;
            FillParticipantFields(selectedHero, newHeroName, newHeroHp, newHeroLevel, newHeroInitiative, inCombat: true);
            SetNewHeroImage(selectedHero?.ImagePath ?? "");
        };
        addHeroBody.Children.Add(combatHeroSelector);
        // Поля в два столбца: так подсказки (например, «Бонус инициативы») не обрезаются.
        var combatHeroFields = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 10
        };
        Grid.SetColumnSpan(newHeroName, 2);
        Grid.SetRow(newHeroHp, 1); Grid.SetColumn(newHeroHp, 0);
        Grid.SetRow(newHeroLevel, 1); Grid.SetColumn(newHeroLevel, 1);
        Grid.SetRow(newHeroInitiative, 2); Grid.SetColumnSpan(newHeroInitiative, 2);
        foreach (var heroInput in new Control[] { newHeroName, newHeroHp, newHeroLevel, newHeroInitiative })
            combatHeroFields.Children.Add(heroInput);
        addHeroBody.Children.Add(combatHeroFields);
        var newHeroImageRow = new WrapPanel();
        newHeroImagePreview.Margin = new Thickness(0, 0, 10, 8);
        newHeroImageStatus.Margin = new Thickness(0, 0, 10, 8);
        newHeroImageStatus.MaxWidth = 220;
        newHeroImageStatus.TextWrapping = TextWrapping.Wrap;
        newHeroImageRow.Children.Add(newHeroImagePreview);
        newHeroImageRow.Children.Add(newHeroImageStatus);
        var pickHeroImageButton = ActionButton("Выбрать изображение…", async () =>
        {
            var picked = await PickImageAsync("Выберите изображение героя");
            if (picked is not null) SetNewHeroImage(picked);
        });
        pickHeroImageButton.Margin = new Thickness(0, 0, 8, 8);
        var clearHeroImageButton = ActionButton("Убрать изображение", () => SetNewHeroImage(""));
        clearHeroImageButton.Margin = new Thickness(0, 0, 0, 8);
        newHeroImageRow.Children.Add(pickHeroImageButton);
        newHeroImageRow.Children.Add(clearHeroImageButton);
        addHeroBody.Children.Add(newHeroImageRow);
        addHeroBody.Children.Add(ActionButton("Добавить героя в бой", () =>
        {
            Hero? savedHero = combatHeroSelector.SelectedIndex > 0 && combatHeroSelector.SelectedIndex - 1 < _heroes.Count
                ? _heroes[combatHeroSelector.SelectedIndex - 1] : null;
            var name = (savedHero?.Name ?? newHeroName.Text)?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                ShowStatus("Введите имя героя.", isError: true);
                return;
            }
            var member = savedHero is null
                ? new EncounterMember
                {
                    Name = name,
                    InitiativeBonus = ParseInt(newHeroInitiative.Text) ?? 0,
                    ImagePath = newHeroImagePath
                }
                : EncounterMember.FromHero(savedHero, newHeroImagePath);
            if (member.MaxHitPoints is null)
                CombatHealth.SetHitPoints(member, Math.Max(0, ParseInt(newHeroHp.Text) ?? 0));
            AddToCombat(encounter, member, heroLevel: savedHero is null ? ParseInt(newHeroLevel.Text) : savedHero.Level);
        }, primary: true));
        var manualHeroSection = Section("Добавить героя вручную", "Инструмент ручного создания участника сохранён.");
        ((StackPanel)manualHeroSection.Child!).Children.Add(addHeroBody);
        return manualHeroSection;
    }

    /// <summary>Блок «Добавить монстра»: выбор монстра из коллекции.</summary>
    private Border BuildCombatMonsterSection(Encounter encounter)
    {
        void AddCombatMonster(Monster monster, string imagePath)
        {
            AddToCombat(encounter, EncounterMember.FromMonster(monster, imagePath), monster);
        }
        var combatMonsterSection = Section("Добавить монстра", "Выберите монстра из коллекции.");
        ((StackPanel)combatMonsterSection.Child!).Children.Add(BuildMonsterPicker(_combatMonsterSort, AddCombatMonster, compact: true));
        return combatMonsterSection;
    }
}
