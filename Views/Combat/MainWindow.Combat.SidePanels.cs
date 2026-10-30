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
    /// <summary>Пересобирает содержимое боковых панелей боя («Герои» и «Монстры»).</summary>
    private void RebuildCombatSidePanels(Encounter encounter)
    {
        _sideHeroPanel.Children.Clear();
        _sideMonsterPanel.Children.Clear();
        _sideStatus = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        _sideStatus2 = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        _sideHeroPanel.Children.Add(_sideStatus);
        _sideMonsterPanel.Children.Add(_sideStatus2);
        _sideHeroPanel.Children.Add(BuildCombatHeroCollectionSection(encounter));
        _sideHeroPanel.Children.Add(BuildManualHeroSection(encounter));
        _sideMonsterPanel.Children.Add(BuildCombatMonsterSection(encounter));
    }

    /// <summary>Блок «Герои из коллекции»: добавление героя в бой без удаления из коллекции.</summary>
    private Border BuildCombatHeroCollectionSection(Encounter encounter)
    {
        var combatSavedHeroes = new StackPanel { Spacing = 4 };
        Func<List<Hero>> getCombatHeroes = () => new List<Hero>();
        void RefreshCombatHeroList()
        {
            combatSavedHeroes.Children.Clear();
            foreach (var hero in getCombatHeroes())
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
                    Text = $"{hero.Name} · ур. {hero.Level?.ToString() ?? "—"} · хиты {hero.HitPoints?.ToString() ?? "—"} · инициатива {FormatModifier(hero.InitiativeBonus)}",
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetColumn(heroText, 1);
                heroRow.Children.Add(heroText);
                var heroAdd = ActionButton("Добавить", () =>
                {
                    if (encounter.Heroes.Any(h => h.HeroId == hero.Id)) { ShowStatus("Этот герой уже добавлен в бой."); return; }
                    var hm = new EncounterMember { HeroId = hero.Id, Name = hero.Name, HitPoints = hero.HitPoints ?? 0, MaxHitPoints = hero.HitPoints ?? 0, InitiativeBonus = hero.InitiativeBonus, ImagePath = hero.ImagePath };
                    hm.Initiative = Random.Shared.Next(1, 21) + hm.InitiativeBonus; encounter.Heroes.Add(hm); SortTurns(encounter); SaveCombat(encounter); ShowCombat(encounter);
                }, primary: true);
                Grid.SetColumn(heroAdd, 2);
                heroRow.Children.Add(heroAdd);
                combatSavedHeroes.Children.Add(heroRow);
            }
        }
        var addHeroSection = Section("Герои из коллекции", "Добавление героя в бой без удаления из коллекции.");
        var addHeroSectionBody = (StackPanel)addHeroSection.Child!;
        addHeroSectionBody.Children.Add(BuildHeroFilters(_combatHeroSort, RefreshCombatHeroList, out getCombatHeroes, compact: true));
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
        var newHeroHp = Input("Хиты");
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
            if (selectedIndex > 0 && selectedIndex - 1 < _heroes.Count)
            {
                var selectedHero = _heroes[selectedIndex - 1];
                newHeroName.Text = selectedHero.Name;
                newHeroInitiative.Text = selectedHero.InitiativeBonus.ToString();
                SetNewHeroImage(selectedHero.ImagePath);
            }
            else
            {
                newHeroName.Text = "";
                newHeroHp.Text = "";
                newHeroLevel.Text = "";
                newHeroInitiative.Text = "";
                SetNewHeroImage("");
            }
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
            var hp = savedHero?.HitPoints ?? ParseInt(newHeroHp.Text) ?? 0;
            var bonus = savedHero?.InitiativeBonus ?? ParseInt(newHeroInitiative.Text) ?? 0;
            if (savedHero is not null && newHeroImagePath != (savedHero.ImagePath ?? ""))
            {
                savedHero.ImagePath = newHeroImagePath;
                try { _store.Save("heroes.json", _heroes); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            var member = new EncounterMember
            {
                Name = name,
                HeroId = savedHero?.Id,
                HitPoints = hp,
                MaxHitPoints = hp,
                InitiativeBonus = bonus,
                ImagePath = newHeroImagePath,
                Count = 1
            };
            encounter.Heroes.Add(member);
            member.Initiative = Random.Shared.Next(1, 21) + member.InitiativeBonus;
            SortTurns(encounter);
            SaveCombat(encounter);
            ShowCombat(encounter);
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
            var member = new EncounterMember
            {
                MonsterId = monster.Id,
                Name = monster.Name,
                ChallengeRating = monster.ChallengeRating,
                HitPoints = monster.EffectiveHitPoints,
                MaxHitPoints = monster.EffectiveHitPoints,
                InitiativeBonus = monster.InitiativeBonus ?? MonsterRules.AbilityModifier(monster.Abilities.GetValueOrDefault("Ловкость", 10)),
                ImagePath = imagePath
            };
            encounter.Monsters.Add(member);
            member.Initiative = Random.Shared.Next(1, 21) + member.InitiativeBonus;
            SortTurns(encounter);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }
        var combatMonsterSection = Section("Добавить монстра", "Выберите монстра из коллекции.");
        ((StackPanel)combatMonsterSection.Child!).Children.Add(BuildMonsterPicker(_combatMonsterSort, AddCombatMonster, compact: true));
        return combatMonsterSection;
    }
}
