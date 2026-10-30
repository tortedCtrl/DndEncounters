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
    private HashSet<Guid> _encounterEditorHeroIds = [];
    private Encounter? _editingEncounter;
    private List<EncounterMember> _draftHeroes = [];
    private List<EncounterMember> _draftMonsters = [];

    private void ShowEncounterEditor(Encounter? encounter)
    {
        _editingEncounter = encounter;
        _draftHeroes = encounter?.Heroes.Select(CloneMember).ToList() ?? [];
        _draftMonsters = encounter?.Monsters.Select(CloneMember).ToList() ?? [];
        var page = NewPage();
        page.Children.Add(Heading(encounter is null ? "Создать энкаунтер" : $"Редактировать: {encounter.Name}",
            "Добавьте героев и монстров, затем сохраните боевую сцену."));
        var nameInput = Input("Название сцены", text: encounter?.Name);
        page.Children.Add(Field("Название энкаунтера", nameInput, required: true));

        var difficultyMeter = CreateDifficultyMeter(out var updateDifficultyMeter);
        var heroesSection = Section("Герои", "Выберите сохранённого героя или создайте нового.");
        var heroesBody = (StackPanel)heroesSection.Child!;
        var heroSelector = Select(
            new[] { "Создать нового" }
                .Concat(_heroes.Select(hero => hero.Name)),
            "Выберите героя");

        heroSelector.SelectedIndex = 0;
        var heroName = Input("Имя героя");
        var heroHp = Input("Хиты (необязательно)");
        var heroLevel = Input("Уровень (необязательно)");
        var heroInitiative = Input("Бонус инициативы (необязательно)");
        var heroImagePath = "";
        var heroImagePreview = new Image { Width = 90, Height = 90, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        var heroImageStatus = new TextBlock { Text = "Изображение не выбрано", VerticalAlignment = VerticalAlignment.Center };
        void SetHeroImage(string path)
        {
            heroImagePath = path ?? "";
            heroImagePreview.Source = TryLoadBitmap(heroImagePath);
            heroImageStatus.Text = string.IsNullOrWhiteSpace(heroImagePath) ? "Изображение не выбрано" : Path.GetFileName(heroImagePath);
        }
        heroSelector.SelectionChanged += (_, _) =>
        {
            var index = heroSelector.SelectedIndex;

            if (index >= 1 && index - 1 < _heroes.Count)
            {
                var hero = _heroes[index - 1];

                heroName.Text = hero.Name;
                heroHp.Text = hero.HitPoints?.ToString() ?? "";
                heroLevel.Text = hero.Level?.ToString() ?? "";
                heroInitiative.Text = hero.InitiativeBonus.ToString();
                SetHeroImage(hero.ImagePath);
            }
            else
            {
                heroName.Text = "";
                heroHp.Text = "";
                heroLevel.Text = "";
                heroInitiative.Text = "";
                SetHeroImage("");
            }
        };
        var heroFields = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,*,*,*"), ColumnSpacing = 10 };
        Grid.SetColumn(heroSelector, 0);
        heroFields.Children.Add(heroSelector);
        foreach (var (input, index) in new[] { (heroHp, 1), (heroLevel, 2), (heroInitiative, 3) })
        {
            Grid.SetColumn(input, index);
            heroFields.Children.Add(input);
        }
        heroesBody.Children.Add(heroFields);
        heroesBody.Children.Add(heroName);
        var heroImageRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        heroImageRow.Children.Add(heroImagePreview);
        heroImageRow.Children.Add(heroImageStatus);
        heroImageRow.Children.Add(ActionButton("Выбрать изображение…", async () =>
        {
            var picked = await PickImageAsync("Выберите изображение героя");
            if (picked is not null) SetHeroImage(picked);
        }));
        heroImageRow.Children.Add(ActionButton("Убрать изображение", () => SetHeroImage("")));
        heroesBody.Children.Add(heroImageRow);

        var heroList = new StackPanel { Spacing = 4 };

        void RefreshHeroList()
        {
            heroList.Children.Clear();

            foreach (var member in _draftHeroes.ToList())
            {
                var name = new TextBlock
                {
                    Text = member.Name,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var info = new TextBlock
                {
                    Text = $"Уровень {(_heroes.FirstOrDefault(hero => hero.Id == member.HeroId)?.Level?.ToString() ?? "—")} · " +
                        $"Хиты {member.HitPoints?.ToString() ?? "—"}",
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var description = new StackPanel
                {
                    Spacing = 3,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };
                description.Children.Add(name);
                description.Children.Add(info);

                Control leftCell = description;
                var draftThumb = TryLoadBitmap(ResolveHeroImagePath(member));
                if (draftThumb is not null)
                {
                    var leftRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
                    leftRow.Children.Add(new Image { Source = draftThumb, Width = 64, Height = 64, Stretch = Stretch.UniformToFill });
                    leftRow.Children.Add(description);
                    leftCell = leftRow;
                }

                var minusButton = ActionButton("−", () =>
                {
                    if (member.Count > 1)
                    {
                        member.Count--;
                        RefreshHeroList();
                        UpdateDifficulty();
                    }
                });

                var amountText = new TextBlock
                {
                    Text = member.Count.ToString(),
                    MinWidth = 24,
                    TextAlignment = Avalonia.Media.TextAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    FontWeight = FontWeight.SemiBold
                };

                var plusButton = ActionButton("+", () =>
                {
                    if (member.Count < 100)
                    {
                        member.Count++;
                        RefreshHeroList();
                        UpdateDifficulty();
                    }
                });

                var quantity = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };

                quantity.Children.Add(new TextBlock
                {
                    Text = "Количество",
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                });

                quantity.Children.Add(minusButton);
                quantity.Children.Add(amountText);
                quantity.Children.Add(plusButton);

                var removeButton = ActionButton("Удалить", () =>
                {
                    _draftHeroes.Remove(member);
                    RefreshHeroList();
                    UpdateDifficulty();
                });

                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                    ColumnSpacing = 12,
                    Margin = new Thickness(8, 4)
                };

                Grid.SetColumn(leftCell, 0);
                Grid.SetColumn(quantity, 1);
                Grid.SetColumn(removeButton, 2);

                row.Children.Add(leftCell);
                row.Children.Add(quantity);
                row.Children.Add(removeButton);

                var card = new Border
                {
                    Padding = new Thickness(8),
                    Margin = new Thickness(0, 2),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Child = row
                };

                card.Classes.Add("dynamic-card");
                heroList.Children.Add(card);
            }
        }

        RefreshHeroList();
        heroesBody.Children.Add(heroList);

        // Список героев, которых можно удалить из общей коллекции.
        var savedHeroesList = new StackPanel { Spacing = 4 };

        void RefreshSavedHeroesList()
        {
            savedHeroesList.Children.Clear();

            foreach (var savedHero in _heroes.ToList())
            {
                var heroNameText = new TextBlock
                {
                    Text = savedHero.Name,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };

                var deleteButton = ActionButton("Удалить из коллекции", () =>
                {
                    var heroId = savedHero.Id;

                    // Удаляем героя из общего списка и списка созданных здесь.
                    _heroes.RemoveAll(hero => hero.Id == heroId);
                    _encounterEditorHeroIds.Remove(heroId);

                    // Убираем этого героя из текущей встречи, если он уже добавлен.
                    _draftHeroes.RemoveAll(member => member.HeroId == heroId);

                    // Сохраняем изменения.
                    _store.Save("heroes.json", _heroes);
                    _store.Save(
                        "encounter_editor_heroes.json",
                        _encounterEditorHeroIds.ToList());

                    // Обновляем выпадающий список.
                    heroSelector.ItemsSource = new[] { "Создать нового" }
                        .Concat(_heroes.Select(hero => hero.Name))
                        .ToArray();
                    heroSelector.SelectedIndex = 0;

                    // Обновляем интерфейс.
                    RefreshSavedHeroesList();
                    RefreshHeroList();
                    UpdateDifficulty();

                    ShowStatus($"Герой «{savedHero.Name}» удалён из коллекции.");
                });

                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8
                };

                var savedThumb = TryLoadBitmap(savedHero.ImagePath);
                if (savedThumb is not null)
                    row.Children.Add(new Image { Source = savedThumb, Width = 48, Height = 48, Stretch = Stretch.UniformToFill });
                heroNameText.Width = 260;
                row.Children.Add(heroNameText);
                row.Children.Add(ActionButton("Добавить", () =>
                {
                    if (_draftHeroes.Any(m => m.HeroId == savedHero.Id)) { ShowStatus("Этот герой уже добавлен."); return; }
                    _draftHeroes.Add(new EncounterMember { HeroId = savedHero.Id, Name = savedHero.Name, HitPoints = savedHero.HitPoints, MaxHitPoints = savedHero.HitPoints, InitiativeBonus = savedHero.InitiativeBonus, ImagePath = savedHero.ImagePath });
                    RefreshHeroList(); UpdateDifficulty();
                }, primary: true));
                row.Children.Add(deleteButton);
                savedHeroesList.Children.Add(row);
            }
        }

        heroesBody.Children.Add(new TextBlock
        {
            Text = "Список созданных героев",
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 8, 0, 4)
        });

        heroesBody.Children.Add(savedHeroesList);
        RefreshSavedHeroesList();

        heroesBody.Children.Add(ActionButton("Добавить героя", () =>
        {
            var index = heroSelector.SelectedIndex;

            if (index < 0)
            {
                ShowStatus("Выберите героя или пункт «Создать нового».", isError: true);
                return;
            }

            Hero hero;

            if (index >= 1)
            {
                if (index - 1 >= _heroes.Count)
                    return;

                hero = _heroes[index - 1];

                // Если выбрано другое изображение, сохраняем его для героя из коллекции.
                if (heroImagePath != (hero.ImagePath ?? ""))
                {
                    hero.ImagePath = heroImagePath;
                    _store.Save("heroes.json", _heroes);
                    RefreshSavedHeroesList();
                }
            }
            else
            {
                var resolvedName = heroName.Text?.Trim();

                if (string.IsNullOrWhiteSpace(resolvedName))
                {
                    ShowStatus("Укажите имя нового героя.", isError: true);
                    return;
                }

                hero = new Hero
                {
                    Name = resolvedName,
                    HitPoints = ParseInt(heroHp.Text),
                    Level = ParseInt(heroLevel.Text),
                    InitiativeBonus = ParseInt(heroInitiative.Text) ?? 0,
                    ImagePath = heroImagePath
                };

                _heroes.Add(hero);

                _encounterEditorHeroIds.Add(hero.Id);
                _store.Save("heroes.json", _heroes);
                _store.Save(
                    "encounter_editor_heroes.json",
                    _encounterEditorHeroIds.ToList());

                heroSelector.ItemsSource = new[] { "Создать нового" }
                    .Concat(_heroes.Select(item => item.Name))
                    .ToArray();

                RefreshSavedHeroesList();

                heroSelector.SelectedIndex = 0;
                SetHeroImage("");
            }

            _draftHeroes.Add(new EncounterMember
            {
                HeroId = hero.Id,
                Name = hero.Name,
                HitPoints = hero.HitPoints,
                MaxHitPoints = hero.HitPoints,
                InitiativeBonus = hero.InitiativeBonus,
                ImagePath = hero.ImagePath,
                Count = 1
            });

            RefreshHeroList();
            UpdateDifficulty();
        }));
        MakeSectionCollapsible(heroesSection);
        page.Children.Add(heroesSection);

        var monstersSection = Section("Монстры", "Можно добавить группу одного монстра; экземпляры будут пронумерованы в бою.");
        var monstersBody = (StackPanel)monstersSection.Child!;
        var monsterPickerHost = new StackPanel();
        monstersBody.Children.Add(Collapsible("Коллекция монстров", monsterPickerHost));

        var monsterList = new StackPanel { Spacing = 4 };

        void RefreshMonsterList()
        {
            monsterList.Children.Clear();

            foreach (var member in _draftMonsters.ToList())
            {
                var monster = _monsters.FirstOrDefault(item => item.Id == member.MonsterId);

                var name = new TextBlock
                {
                    Text = member.Name,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var info = new TextBlock
                {
                    Text = $"Опасность {member.ChallengeRating} · Опыт {FormatXp(MonsterRules.ExperienceFor(member.ChallengeRating))} · Хиты {member.HitPoints?.ToString() ?? "—"}",
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var description = new StackPanel
                {
                    Spacing = 3,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };
                description.Children.Add(name);
                description.Children.Add(info);

                var minusButton = ActionButton("−", () =>
                {
                    if (member.Count > 1)
                    {
                        member.Count--;
                        RefreshMonsterList();
                        UpdateDifficulty();
                    }
                });

                var amountText = new TextBlock
                {
                    Text = member.Count.ToString(),
                    MinWidth = 24,
                    TextAlignment = Avalonia.Media.TextAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    FontWeight = FontWeight.SemiBold
                };

                var plusButton = ActionButton("+", () =>
                {
                    if (member.Count < 100)
                    {
                        member.Count++;
                        RefreshMonsterList();
                        UpdateDifficulty();
                    }
                });

                var quantity = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };
                quantity.Children.Add(new TextBlock
                {
                    Text = "Количество",
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                });
                quantity.Children.Add(minusButton);
                quantity.Children.Add(amountText);
                quantity.Children.Add(plusButton);

                var removeButton = ActionButton("Удалить", () =>
                {
                    _draftMonsters.Remove(member);
                    RefreshMonsterList();
                    UpdateDifficulty();
                });

                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                    ColumnSpacing = 12,
                    Margin = new Thickness(8, 4)
                };

                Grid.SetColumn(description, 0);
                Grid.SetColumn(quantity, 1);
                Grid.SetColumn(removeButton, 2);

                row.Children.Add(description);
                row.Children.Add(quantity);
                row.Children.Add(removeButton);

                var cardContent = new StackPanel
                {
                    Spacing = 8
                };

                // Показываем изображение, выбранное для этого участника энкаунтера.
                if (!string.IsNullOrWhiteSpace(member.ImagePath) &&
                    File.Exists(member.ImagePath))
                {
                    try
                    {
                        cardContent.Children.Add(new Avalonia.Controls.Image
                        {
                            Source = new Bitmap(member.ImagePath),
                            Width = 140,
                            Height = 110,
                            Stretch = Avalonia.Media.Stretch.Uniform,
                            HorizontalAlignment =
                                Avalonia.Layout.HorizontalAlignment.Left
                        });
                    }
                    catch (Exception ex) when (
                        ex is IOException or
                        UnauthorizedAccessException or
                        ArgumentException)
                    {
                        // Если изображение недоступно, карточка всё равно отображается.
                    }
                }

                cardContent.Children.Add(row);

                var card = new Border
                {
                    Padding = new Thickness(8),
                    Margin = new Thickness(0, 2),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Child = cardContent
                };

                card.Classes.Add("dynamic-card");
                monsterList.Children.Add(card);
            }
        }

        RefreshMonsterList();
        monstersBody.Children.Add(Collapsible("Монстры в энкаунтере", monsterList));

        // Монстры выбираются из списка, как в бою: фильтры, сортировка и выбор изображения.
        monsterPickerHost.Children.Add(BuildMonsterPicker(_editorMonsterSort, (monster, imagePath) =>
        {
            _draftMonsters.Add(new EncounterMember
            {
                MonsterId = monster.Id,
                Name = monster.Name,
                ChallengeRating = monster.ChallengeRating,
                Count = 1,
                HitPoints = monster.EffectiveHitPoints,
                MaxHitPoints = monster.EffectiveHitPoints,
                InitiativeBonus = monster.InitiativeBonus ?? MonsterRules.AbilityModifier(monster.Abilities.GetValueOrDefault("Ловкость", 10)),
                ImagePath = imagePath
            });
            RefreshMonsterList();
            UpdateDifficulty();
        }));
        MakeSectionCollapsible(monstersSection);
        page.Children.Add(monstersSection);

        page.Children.Add(difficultyMeter);
        void UpdateDifficulty() => updateDifficultyMeter(_draftHeroes, _draftMonsters);
        UpdateDifficulty();

        page.Children.Add(ActionButton("Отмена", ShowEncounterCollection));
        page.Children.Add(ActionButton("Сохранить энкаунтер", () =>
        {
            if (string.IsNullOrWhiteSpace(nameInput.Text))
            {
                ShowStatus("Введите название энкаунтера.", isError: true);
                return;
            }
            if (_draftHeroes.Count == 0 || _draftMonsters.Count == 0)
            {
                ShowStatus("Добавьте хотя бы одного героя и одного монстра.", isError: true);
                return;
            }
            var saved = encounter ?? new Encounter();
            saved.Name = nameInput.Text.Trim();
            saved.Heroes = _draftHeroes.Select(CloneMember).ToList();
            saved.Monsters = _draftMonsters.Select(CloneMember).ToList();
            if (encounter is null)
                _encounters.Add(saved);
            try
            {
                _store.Save("heroes.json", _heroes);
                _store.Save("encounters.json", _encounters);
                ShowEncounterCollection();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShowStatus($"Не удалось сохранить энкаунтер: {exception.Message}", isError: true);
            }
        }, primary: true));
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }

    private static void RefreshDraftList(StackPanel panel, List<EncounterMember> members)
    {
        panel.Children.Clear();
        if (members.Count == 0)
        {
            panel.Children.Add(new TextBlock { Text = "Пока никого нет.", FontSize = 12, Foreground = Brush.Parse("#9299A6") });
            return;
        }
        foreach (var member in members)
            panel.Children.Add(new TextBlock { Text = $"{member.Name}{(member.Count > 1 ? $" × {member.Count}" : "")} · хиты {member.HitPoints?.ToString() ?? "—"}" });
    }
}
