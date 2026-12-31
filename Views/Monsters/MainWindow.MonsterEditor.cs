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
    private static readonly string[] SheetLanguages = ["Общий", "Дварфийский", "Эльфийский", "Великаний", "Гномий", "Гоблинский", "Полуросликов", "Орочий", "Бездны", "Небесный", "Драконий", "Глубинная речь", "Инфернальный", "Первичный", "Сильван", "Подземный"];
    internal static CollectionFields<Monster> MonsterFields(IEnumerable<Monster> monsters)
    {
        var fields = new CollectionFields<Monster>(monsters, m => m.Name);
        fields.Text("Тип", m => m.Type, pickerLabel: "Все типы");
        fields.Text("Размер", m => m.Size, pickerLabel: "Все размеры");
        fields.Ranked("Опасность", m => m.ChallengeRating, MonsterRules.ChallengeRatings, "По опасности", "Любая опасность");
        fields.Text("Мировоззрение", m => m.Alignment);
        return fields;
    }

    private readonly Dictionary<string, Control> _monsterFields = [];
    private readonly Dictionary<DamageType, ComboBox> _damageModifiers = [];
    private Monster? _editingMonster;
    private int _pendingSelectedImage;
    private TextBlock? _challengeHints;

    private void ShowMonsterEditor(Monster? monster)
    {
        _editingMonster = monster;
        _pendingImages = monster?.ImagePaths.ToList() ?? [];
        _monsterFields.Clear();
        var page = NewPage();
        page.Children.Add(Heading(monster is null ? "Создать монстра" : $"Редактировать: {monster.Name}",
            $"Пустые значения рекомендаций будут рассчитаны по таблице {GameRules.MonsterSource}."));
        var overview = Section("Основное", "Поля со звёздочкой обязательны.");
        var main = (StackPanel)overview.Child!;
        var mainGrid = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("2*,*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 14 };
        var name = AddTextField(mainGrid, "Имя", "Например, древний красный дракон", "Name", true, 0, 0, monster?.Name);
        var size = AddComboField(mainGrid, "Размер", CreatureChoices.Sizes, "Выберите размер", "Size", true, 1, 0, monster?.Size);
        var type = AddComboField(mainGrid, "Тип", CreatureChoices.Types, "Выберите тип", "Type", true, 2, 0, monster?.Type);
        AddComboField(mainGrid, "Мировоззрение",
            ["Законно-доброе", "Нейтрально-доброе", "Хаотично-доброе", "Законно-нейтральное", "Нейтральное", "Хаотично-нейтральное", "Законно-злое", "Нейтрально-злое", "Хаотично-злое", "Без мировоззрения"],
            "Выберите мировоззрение", "Alignment", false, 0, 1, monster?.Alignment);
        main.Children.Add(mainGrid);
        page.Children.Add(overview);

        var challenge = Section("Опасность, защита и хиты",
            $"Рекомендации соответствуют таблице характеристик чудовищ на основе показателя опасности {GameRules.MonsterSource}.");
        var challengeBody = (StackPanel)challenge.Child!;
        _challengeHints = new TextBlock
        {
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = MutedBrushValue
        };
        challengeBody.Children.Add(_challengeHints);
        var challengeGrid = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12 };
        var cr = AddComboField(challengeGrid, "Опасность", MonsterRules.ChallengeRatings, "Выберите опасность", "ChallengeRating", true, 0, 0, monster?.ChallengeRating ?? "0");
        AddTextField(challengeGrid, "Класс доспеха", "", "ArmorClass", true, 1, 0, monster?.ArmorClass?.ToString());
        AddTextField(challengeGrid, "Тип защиты", "Например, природный доспех", "ArmorType", false, 2, 0, monster?.ArmorType);
        challengeBody.Children.Add(challengeGrid);
        var hpGrid = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("3*,*,*,*"), ColumnSpacing = 12, Margin = new Thickness(0, 12, 0, 0) };
        AddTextField(hpGrid, "Среднее количество хитов", "", "AverageHitPoints", true, 0, 0, monster?.AverageHitPoints?.ToString());
        AddTextField(hpGrid, "Количество костей", "Например, 1", "HitDiceCount", true, 1, 0, monster?.HitDiceCount?.ToString());
        AddComboField(hpGrid, "Вид кости", ["d4", "d6", "d8", "d10", "d12", "d20"], "Выберите кость", "HitDie", true, 2, 0, monster?.HitDie ?? "d8");
        AddTextField(hpGrid, "Модификатор хитов", "Необязательно", "HitPointModifier", false, 3, 0, monster?.HitPointModifier?.ToString());
        foreach (var hpKey in new[] { "AverageHitPoints", "HitPointModifier" })
            if (_monsterFields[hpKey] is TextBox hpInput)
                hpInput.TextChanged += (_, _) => UpdateDerivedHints();
        challengeBody.Children.Add(hpGrid);
        page.Children.Add(challenge);
        cr.SelectionChanged += (_, _) =>
        {
            UpdateChallengeHints(cr);
            UpdateDerivedHints();
        };
        UpdateChallengeHints(cr);

        if (_monsterFields["HitDie"] is ComboBox hitDieSelector)
        {
            // При ручном изменении кости обновляем подсказки.
            hitDieSelector.SelectionChanged += (_, _) =>
            {
                UpdateDerivedHints();
            };

            // При изменении размера автоматически выбираем рекомендуемую кость.
            size.SelectionChanged += (_, _) =>
            {
                if (size.SelectedItem is not string selectedSize)
                    return;

                var recommendedDie = selectedSize switch
                {
                    "Крошечный" => "d4",
                    "Маленький" => "d6",
                    "Средний" => "d8",
                    "Большой" => "d10",
                    "Огромный" => "d12",
                    "Гигантский" => "d20",
                    _ => null
                };

                if (recommendedDie != null)
                {
                    hitDieSelector.SelectedItem = recommendedDie;
                    UpdateDerivedHints();
                }
            };
        }

        var abilitiesSection = Section("Характеристики", "Значения от 1 до 30; модификаторы рассчитываются автоматически.");
        var abilities = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 12 };
        for (var i = 0; i < MonsterRules.AbilityNames.Length; i++)
        {
            var nameIndex = i;
            var key = $"Ability:{MonsterRules.AbilityNames[i]}";
            var value = monster?.Abilities.GetValueOrDefault(MonsterRules.AbilityNames[i], 10).ToString() ?? "";
            var input = Input("10", text: value);
            input.TextChanged += (_, _) =>
            {
                UpdateAbilityModifier(nameIndex, input);
                UpdateDerivedHints();
            };
            var field = new StackPanel { Spacing = 6 };
            field.Children.Add(Label(MonsterRules.AbilityNames[i], true));
            _monsterFields[key] = input;
            field.Children.Add(input);
            var hint = new TextBlock { FontSize = 11, Foreground = Brush.Parse("#8992A1") };
            hint.Name = $"ModifierHint{i}";
            field.Children.Add(hint);
            Grid.SetColumn(field, i % 3);
            Grid.SetRow(field, i / 3);
            abilities.Children.Add(field);
            UpdateAbilityHint(hint, input);
        }
        ((StackPanel)abilitiesSection.Child!).Children.Add(abilities);
        page.Children.Add(abilitiesSection);

        var combatSection = Section("Боевые параметры", "Спасброски и навыки можно выбрать множественным выбором.");
        var combatFields = (StackPanel)combatSection.Child!;
        // Слева спасброски, под ними скорость; справа навыки тремя столбцами по 6.
        var combatGrid = new FormGrid()
        {
            ColumnDefinitions = new ColumnDefinitions("*,3*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 12,
            RowSpacing = 12
        };
        AddMultiSelect(combatGrid, "Спасброски", MonsterRules.AbilityNames, "SavingThrows", 0, 0, monster?.SavingThrows);
        AddTextField(combatGrid, "Скорость", "Например, 9 м, полёт 18 м", "Speed", false, 0, 1, monster?.Speed);
        AddMultiSelect(combatGrid, "Навыки", ["Атлетика", "Акробатика", "Ловкость рук", "Скрытность",
            "Анализ", "История", "Магия", "Природа", "Религия",
            "Восприятие", "Выживание", "Медицина", "Проницательность", "Уход за животными",
            "Выступление", "Запугивание", "Обман", "Убеждение"],
            "Skills", 1, 0, monster?.Skills, columns: 3, rowSpan: 2);
        combatFields.Children.Add(combatGrid);
        var combatOptions = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, Margin = new Thickness(0, 12, 0, 0) };
        AddTextField(combatOptions, "Пассивное восприятие", "10 + Восприятие", "PassivePerception", false, 0, 0, monster?.PassivePerception?.ToString());
        AddTextField(combatOptions, "Бонус к инициативе", "По умолчанию равен модификатору Ловкости", "InitiativeBonus", false, 1, 0, monster?.InitiativeBonus?.ToString());
        combatFields.Children.Add(combatOptions);
        UpdateDerivedHints();
        page.Children.Add(combatSection);

        var specialSection = Section("Особые свойства", "Сопротивления, иммунитеты, чувства, языки и среда обитания.");
        var special = (StackPanel)specialSection.Child!;
        var specialGrid = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), ColumnSpacing = 12, RowSpacing = 12 };
        string[] languages = [..SheetLanguages, "Телепатия"];
        AddDamageModifierBlock(specialGrid, 0, 0, 2, monster);
        AddMultiSelect(specialGrid, "Иммунитеты к состояниям", CreatureChoices.Conditions, "ConditionImmunities", 1, 0, SplitChoices(monster?.ConditionImmunities));
        AddTextField(specialGrid, "Чувства", "Например, тёмное зрение 36 м", "Senses", false, 1, 1, monster?.Senses);
        // Языки занимают всю ширину блока в четыре столбца.
        AddMultiSelect(specialGrid, "Языки", languages, "Languages", 0, 2, SplitChoices(monster?.Languages), columns: 4, columnSpan: 2);
        AddTextField(specialGrid, "Среда обитания", "Например, горы", "Habitat", false, 0, 3, monster?.Habitat, columnSpan: 2);
        special.Children.Add(specialGrid);
        page.Children.Add(specialSection);

        var descriptionSection = Section("Описание и действия", "Пустые разделы не появятся в статблоке.");
        var descriptions = (StackPanel)descriptionSection.Child!;
        var features = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
        AddTextField(features, "Особенности", "Описание особенностей существа", "Traits", false, 0, 0, monster?.Traits, multiline: true);
        AddTextField(features, "Действия", "Описание действий", "Actions", false, 1, 0, monster?.Actions, multiline: true);
        descriptions.Children.Add(features);
        var spellEditor = new StackPanel { Spacing = 20, IsVisible = false };
        var readSpellcasting = AddSpellcastingEditor(descriptions, monster?.Spellcasting, name, cr, spellEditor);
        var descriptionGrid = new FormGrid() { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 12 };
        AddTextField(descriptionGrid, "Бонусные действия", "Описание бонусных действий.", "BonusActions", false, 0, 0, monster?.BonusActions, multiline: true);
        AddTextField(descriptionGrid, "Реакции", "Описание реакций.", "Reactions", false, 1, 0, monster?.Reactions, multiline: true);
        AddTextField(descriptionGrid, "Легендарные действия", "Описание легендарных действий.", "LegendaryActions", false, 0, 1, monster?.LegendaryActions, multiline: true);
        AddTextField(descriptionGrid, "Логово", "Описание действий логова.", "Lair", false, 1, 1, monster?.Lair, multiline: true);
        _monsterFields["Description"] = Input("Внешность, повадки или заметные детали", multiline: true, text: monster?.Description);
        descriptions.Children.Add(descriptionGrid);
        descriptions.Children.Add(Field("Краткое описание", (TextBox)_monsterFields["Description"]));
        page.Children.Add(descriptionSection);

        var imagesSection = Section("Изображения",
            "Добавьте любое количество изображений. Нажмите на изображение, чтобы сделать его основным (оно показывается в списке монстров).");
        var imagesBody = (StackPanel)imagesSection.Child!;
        var imageThumbs = new WrapPanel { Orientation = Orientation.Horizontal };
        imagesBody.Children.Add(imageThumbs);
        var imageStatus = new TextBlock
        {
            Foreground = MutedBrushValue,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };
        imagesBody.Children.Add(imageStatus);
        _pendingSelectedImage = monster?.SelectedImageIndex is int savedIndex && savedIndex >= 0 && savedIndex < _pendingImages.Count
            ? savedIndex
            : 0;
        void RefreshImageThumbs()
        {
            _pendingSelectedImage = Math.Clamp(_pendingSelectedImage, 0, Math.Max(0, _pendingImages.Count - 1));
            imageStatus.Text = _pendingImages.Count > 0
                ? $"Загружено изображений: {_pendingImages.Count}. Основное: №{_pendingSelectedImage + 1}. Нажмите на другое изображение, чтобы выбрать его основным. Если не выбрать, основным будет первое."
                : "Изображения не добавлены";
            imageThumbs.Children.Clear();
            for (var imageIndex = 0; imageIndex < _pendingImages.Count; imageIndex++)
            {
                var capturedIndex = imageIndex;
                var isMain = capturedIndex == _pendingSelectedImage;
                var tile = new Grid { Width = 112, Height = 100, Margin = new Thickness(4) };
                var bitmap = TryLoadBitmap(_pendingImages[capturedIndex]);
                var frame = new Border
                {
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(6),
                    BorderBrush = isMain ? Brush.Parse("#C69A53") : Brushes.Transparent,
                    Background = Brushes.Transparent,
                    ClipToBounds = true,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Child = bitmap is null
                        ? new TextBlock
                        {
                            Text = "Изображение утеряно",
                            TextWrapping = TextWrapping.Wrap,
                            FontSize = 11,
                            Foreground = Brush.Parse("#D97777"),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                        : new Image { Source = bitmap, Stretch = Stretch.UniformToFill }
                };
                ToolTip.SetTip(frame, isMain ? "Основное изображение" : "Сделать основным");
                frame.PointerPressed += (_, _) =>
                {
                    _pendingSelectedImage = capturedIndex;
                    RefreshImageThumbs();
                };
                tile.Children.Add(frame);
                if (isMain)
                    tile.Children.Add(new Border
                    {
                        Background = Brush.Parse("#C69A53"),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(6, 2),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(6),
                        IsHitTestVisible = false,
                        Child = new TextBlock
                        {
                            Text = "★ Основное",
                            FontSize = 11,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = Brush.Parse("#17130D")
                        }
                    });
                var remove = new Button
                {
                    Content = "✕",
                    Foreground = Brush.Parse("#FFFFFF"),
                    Background = Brush.Parse("#D62828"),
                    Padding = new Thickness(3),
                    Width = 24,
                    Height = 24,
                    Margin = new Thickness(6),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top
                };
                remove.Click += (_, _) =>
                {
                    _pendingImages.RemoveAt(capturedIndex);
                    if (capturedIndex < _pendingSelectedImage) _pendingSelectedImage--;
                    else if (capturedIndex == _pendingSelectedImage) _pendingSelectedImage = 0;
                    RefreshImageThumbs();
                };
                tile.Children.Add(remove);
                imageThumbs.Children.Add(tile);
            }
        }
        RefreshImageThumbs();
        imagesBody.Children.Add(ActionButton("Загрузить изображения…", async () =>
        {
            try
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Выберите изображения монстра",
                    AllowMultiple = true,
                    FileTypeFilter =
                    [
                        new FilePickerFileType("Изображения")
                        {
                            Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"]
                        }
                    ]
                });
                foreach (var file in files)
                {
                    var localPath = await GetImagePathAsync(file);
                    if (localPath is not null)
                        _pendingImages.Add(_store.ImportImage(localPath));
                }
                RefreshImageThumbs();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                ShowStatus($"Не удалось загрузить изображение: {exception.Message}", isError: true);
            }
        }));
        page.Children.Add(imagesSection);

        var actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        actions.Children.Add(ActionButton("Отмена", () =>
        {
            if (monster is null)
                ShowHome();
            else
                ShowMonsterCollection();
        }));
        actions.Children.Add(ActionButton(monster is null ? "Сохранить монстра" : "Сохранить изменения", () =>
        {
            if (spellEditor.IsVisible)
            {
                ShowToast(new TextBlock
                {
                    Text = "Сначала сохраните заклинание или отмените его создание.",
                    TextWrapping = TextWrapping.Wrap
                });
                return;
            }
            SaveMonster(monster, readSpellcasting());
        }, primary: true));
        actions.Children.Add(ActionButton("Продолжить позже", () =>
        {
            if (spellEditor.IsVisible) { ShowToast(Card("Сначала завершите ввод заклинания")); return; }
            SaveMonster(monster, readSpellcasting(), true);
        }));
        page.Children.Add(actions);
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }
}
