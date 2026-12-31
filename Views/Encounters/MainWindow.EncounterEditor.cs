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
    internal static CollectionFields<Encounter> EncounterFields(IEnumerable<Encounter> encounters) =>
        new(encounters, e => e.Name, "Поиск по названию", "По названию");

    private HashSet<Guid> _encounterEditorHeroIds => _library.EditorHeroIds;

    private void SaveEditorHeroIds(Guid changedId)
    {
        try
        {
            _store.Save("encounter_editor_heroes.json", _encounterEditorHeroIds.ToList(), changedId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowStatus($"Коллекция героев сохранена. Не удалось сохранить список редактора. {ex.Message}", isError: true);
        }
    }
    private Encounter? _editingEncounter;
    private List<EncounterMember> _draftHeroes = [];
    private List<EncounterMember> _draftMonsters = [];

    private void ShowEncounterEditor(Encounter? encounter, bool fromDraft = false)
    {
        _editingEncounter = encounter;
        int teams = Math.Max(2, encounter?.TeamCount ?? 2);
        _draftHeroes = encounter?.Heroes.Select(CloneMember).ToList() ?? [];
        _draftMonsters = encounter?.Monsters.Select(CloneMember).ToList() ?? [];
        var page = NewPage();
        page.Children.Add(Heading(encounter is null ? "Создать энкаунтер" : $"Редактировать: {encounter.Name}",
            encounter?.Combat is null
                ? "Добавьте героев и монстров, затем сохраните боевую сцену."
                : "Вы редактируете подготовленный состав. Участники начатого боя не изменятся."));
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
        var heroHp = Input("Макс. хиты (необязательно)");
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

            var hero = index >= 1 && index <= _heroes.Count ? _heroes[index - 1] : null;
            FillParticipantFields(hero, heroName, heroHp, heroLevel, heroInitiative, inCombat: false);
            SetHeroImage(hero?.ImagePath ?? "");
        };
        var heroFields = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("2*,*,*,*"), ColumnSpacing = 10 };
        Grid.SetColumn(heroSelector, 0);
        heroFields.Children.Add(heroSelector);
        foreach (var (input, index) in new[] { (heroHp, 1), (heroLevel, 2), (heroInitiative, 3) })
        {
            Grid.SetColumn(input, index);
            heroFields.Children.Add(input);
        }
        heroesBody.Children.Add(heroFields);
        heroesBody.Children.Add(heroName);
        var heroImageRow = new WrapPanel { ItemSpacing = 10, LineSpacing = 8 };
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

        Button addTeam = null!;
        addTeam = ActionButton($"+ Команда {teams+1}", () =>
        {
            teams++;
            addTeam.Content = $"+ Команда {teams+1}";
            ShowStatus($"Добавлена команда {teams}");
        });
        page.Children.Add(addTeam);
        Grid BuildDraftRow(Control description, EncounterMember member, List<EncounterMember> group, Action refresh)
        {
            void RefreshAfterChange()
            {
                refresh();
                UpdateDifficulty();
            }

            var quantity = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button team = null!;
            team = ActionButton($"Команда {member.Team}", () => team.Content = $"Команда {member.Team = member.Team % teams + 1}");
            quantity.Children.Add(team);
            quantity.Children.Add(new TextBlock { Text = "Количество", VerticalAlignment = VerticalAlignment.Center });
            quantity.Children.Add(ActionButton("−", () =>
            {
                if (member.Count <= 1) return;
                member.Count--;
                RefreshAfterChange();
            }));
            quantity.Children.Add(new TextBlock
            {
                Text = member.Count.ToString(),
                MinWidth = 24,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeight.SemiBold
            });
            quantity.Children.Add(ActionButton("+", () =>
            {
                if (member.Count >= 100) return;
                member.Count++;
                RefreshAfterChange();
            }));
            var removeButton = ActionButton("Удалить", () =>
            {
                group.Remove(member);
                RefreshAfterChange();
            });

            var row = new FormGrid()
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                ColumnSpacing = 12,
                Margin = new Thickness(8, 4)
            };
            Grid.SetColumn(quantity, 1);
            Grid.SetColumn(removeButton, 2);
            row.Children.Add(description);
            row.Children.Add(quantity);
            row.Children.Add(removeButton);
            return row;
        }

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
                    Text = $"Уровень {HeroLevel(member)?.ToString() ?? "—"} · " +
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
                var draftThumb = TryLoadBitmap(member.ImagePath);
                if (draftThumb is not null)
                {
                    var leftRow = new WrapPanel { ItemSpacing = 10, LineSpacing = 8 };
                    leftRow.Children.Add(new Image { Source = draftThumb, Width = 64, Height = 64, Stretch = Stretch.UniformToFill });
                    leftRow.Children.Add(description);
                    leftCell = leftRow;
                }

                var row = BuildDraftRow(leftCell, member, _draftHeroes, RefreshHeroList);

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

        void AddDraftHero(Hero hero, string? imagePath = null)
        {
            if (ContainsHero(_draftHeroes, hero.Id))
            {
                ShowStatus("Этот герой уже добавлен.");
                return;
            }
            _draftHeroes.Add(EncounterMember.FromHero(hero, imagePath));
            RefreshHeroList();
            UpdateDifficulty();
        }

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
                    if (!TrySaveHeroes(_heroes.Where(hero => hero.Id != heroId).ToList(), heroId)) return;
                    _heroes.RemoveAll(hero => hero.Id == heroId);
                    _encounterEditorHeroIds.Remove(heroId);

                    // Участники начатого боя удаляются только из самого боя.
                    if (encounter?.Combat is null)
                        _draftHeroes.RemoveAll(member => member.HeroId == heroId);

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
                    SaveEditorHeroIds(heroId);
                });

                var row = new WrapPanel
                {
                    ItemSpacing = 8, LineSpacing = 8
                };

                var savedThumb = TryLoadBitmap(savedHero.ImagePath);
                if (savedThumb is not null)
                    row.Children.Add(new Image { Source = savedThumb, Width = 48, Height = 48, Stretch = Stretch.UniformToFill });
                heroNameText.MaxWidth = 240;
                row.Children.Add(heroNameText);
                row.Children.Add(ActionButton("Добавить", () => AddDraftHero(savedHero), primary: true));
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
            var participantImage = heroImagePath;

            if (index >= 1)
            {
                if (index - 1 >= _heroes.Count)
                    return;

                hero = _heroes[index - 1];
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
                    MaxHitPoints = ParseInt(heroHp.Text),
                    Level = ParseInt(heroLevel.Text),
                    InitiativeBonus = ParseInt(heroInitiative.Text) ?? 0,
                    ImagePath = heroImagePath
                };

                if (!TrySaveHeroes([.. _heroes, hero], hero.Id)) return;
                _heroes.Add(hero);

                _encounterEditorHeroIds.Add(hero.Id);
                SaveEditorHeroIds(hero.Id);

                heroSelector.ItemsSource = new[] { "Создать нового" }
                    .Concat(_heroes.Select(item => item.Name))
                    .ToArray();

                RefreshSavedHeroesList();

                heroSelector.SelectedIndex = 0;
                SetHeroImage("");
            }

            AddDraftHero(hero, participantImage);
        }));
        MakeSectionCollapsible(heroesSection);
        page.Children.Add(heroesSection);

        var monstersSection = Section("Монстры", "Можно добавить группу одного монстра; экземпляры будут пронумерованы в бою.");
        var monstersBody = (StackPanel)monstersSection.Child!;
        var monsterPickerHost = new StackPanel();
        monstersBody.Children.Add(Collapsible("Коллекция и бестиарий", monsterPickerHost));

        var monsterList = new StackPanel { Spacing = 4 };

        void RefreshMonsterList()
        {
            monsterList.Children.Clear();

            foreach (var member in _draftMonsters.ToList())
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

                var row = BuildDraftRow(description, member, _draftMonsters, RefreshMonsterList);

                var cardContent = new StackPanel
                {
                    Spacing = 8
                };

                // Показываем изображение, выбранное для этого участника энкаунтера.
                if (TryLoadBitmap(member.ImagePath) is { } portrait)
                {
                    cardContent.Children.Add(new Image
                    {
                        Source = portrait,
                        Width = 140,
                        Height = 110,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Left
                    });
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
            _draftMonsters.Add(EncounterMember.FromMonster(monster, imagePath));
            RefreshMonsterList();
            UpdateDifficulty();
        }));
        MakeSectionCollapsible(monstersSection);
        page.Children.Add(monstersSection);

        page.Children.Add(difficultyMeter);
        void UpdateDifficulty() => updateDifficultyMeter(_draftHeroes, _draftMonsters);
        UpdateDifficulty();

        page.Children.Add(ActionButton("Продолжить позже", () => KeepDraft(new Encounter
        {
            Name = nameInput.Text?.Trim() ?? "", TeamCount = teams,
            Heroes = _draftHeroes.Select(CloneMember).ToList(), Monsters = _draftMonsters.Select(CloneMember).ToList()
        })));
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
            var before = (saved.Name, saved.Heroes, saved.Monsters, saved.TeamCount);
            saved.Name = nameInput.Text.Trim();
            saved.TeamCount = teams;
            saved.Heroes = _draftHeroes.Select(CloneMember).ToList();
            saved.Monsters = _draftMonsters.Select(CloneMember).ToList();
            try
            {
                _store.Save<Encounter>("encounters.json", encounter is null || fromDraft ? [.. _encounters, saved] : _encounters, saved.Id);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                (saved.Name, saved.Heroes, saved.Monsters, saved.TeamCount) = before;
                ShowStatus($"Не удалось сохранить энкаунтер: {exception.Message}", isError: true);
                return;
            }
            if (encounter is null || fromDraft) _encounters.Add(saved);
            ShowEncounterCollection();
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
