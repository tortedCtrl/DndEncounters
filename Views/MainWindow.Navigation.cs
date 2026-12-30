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
    private int _openMenu = -1;
    private bool _isLightTheme = true;
    private static readonly string[] MenuNames = ["Создание", "Коллекция", "Библиотека"];

    private static readonly string[][] MenuItems =
    [
        ["Монстр", "Персонаж", "Энкаунтер", "Заклинание", "Снаряжение", "Магический предмет", "Предыстория",
            "Черта", "Раса", "Класс", "Подкласс", "Кампания"],
        ["Монстр", "Персонаж", "Энкаунтер", "Заклинание", "Снаряжение", "Магический предмет", "Предыстория",
            "Черта", "Раса", "Класс", "Подкласс", "Кампания"],
        ["Бестиарий", "Снаряжение", "Список заклинаний", "Магические предметы", "Черты", "Расы", "Предыстории", "Классы"]
    ];

    private void BuildNavigation()
    {
        NavigationPanel.Children.Clear();
        var settingsButton = new Button { Content = "⚙", Classes = { "quiet" }, Width = 54, MinWidth = 40, Height = 44 };
        ToolTip.SetTip(settingsButton, "Настройки");
        settingsButton.Click += async (_, _) => { if (!BlockSheetExit()) await ShowSettingsAsync(); };
        NavigationPanel.Children.Add(settingsButton);
        var homeButton = new Button { Content = "Главная", Classes = { "nav", "home" } };
        homeButton.Click += (_, _) =>
        {
            if (BlockSheetExit()) return;
            _openMenu = -1;
            BuildMenu();
            ShowHome();
        };
        NavigationPanel.Children.Add(homeButton);
        for (var index = 0; index < MenuNames.Length; index++)
        {
            var menuIndex = index;
            var button = new Button
            {
                Content = MenuNames[index],
                Classes = { "nav" }
            };
            button.Click += (_, _) =>
            {
                if (BlockSheetExit()) return;
                var previousMenu = _openMenu;
                _openMenu = _openMenu == menuIndex ? -1 : menuIndex;
                if (_openMenu >= 0)
                    _lastMenuIndex = menuIndex;
                // При повторном нажатии на тот же раздел закрываем/оставляем меню
                // без повторного запуска анимации. Плавный переход нужен при смене раздела.
                BuildMenu(animate: _openMenu >= 0 && previousMenu != menuIndex);
            };
            NavigationPanel.Children.Add(button);
        }
        BuildMenu();
    }

    private void BuildMenu(bool animate = false)
    {
#if MOBILE
        UpdateArrows();
#endif
        MenuPanel.Children.Clear();
        MenuPanel.IsVisible = _openMenu >= 0;
        if (_openMenu < 0)
            return;
        if (animate)
        {
            MenuPanel.Opacity = 0;
            MenuPanel.Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(220),
                    Easing = new CubicEaseOut()
                }
            };
            Avalonia.Threading.Dispatcher.UIThread.Post(() => MenuPanel.Opacity = 1,
                Avalonia.Threading.DispatcherPriority.Render);
        }
        else
        {
            MenuPanel.Transitions = null;
            MenuPanel.Opacity = 1;
        }

        foreach (var item in MenuItems[_openMenu])
        {
            var available = _openMenu switch
            {
                0 or 1 => item is "Монстр" or "Персонаж" or "Энкаунтер" or "Заклинание" or "Снаряжение" or "Магический предмет"
                    or "Предыстория" or "Черта" or "Раса" or "Класс" or "Подкласс",
                2 => item is "Список заклинаний" or "Снаряжение" or "Классы" or "Черты" or "Расы" or "Предыстории",
                _ => false
            };
            var button = new Button
            {
                Content = item,
                Classes = { available ? "quiet" : "nav" },
                IsEnabled = available,
                Opacity = available ? 1 : 0.45
            };
            if (available)
            {
                button.Click += (_, _) =>
                {
                    if (BlockSheetExit()) return;
                    _openMenu = -1;
                    BuildMenu();
                    // Создание из главного меню не наследует открытый ранее лист.
                    if (_lastMenuIndex == 0)
                    {
                        _screens.Remove(ScreenLevel.Sheet);
                        _screens.Remove(ScreenLevel.Catalog);
                    }
                    if (_lastMenuIndex == 2)
                    {
                        if (item == "Список заклинаний") ShowSpellLibrary();
                        else if (item == "Снаряжение") ShowEquipmentLibrary();
                        else if (item == "Классы") ShowClassLibrary();
                        else if (item == "Расы") ShowRaceLibrary();
                        else if (item == "Черты") ShowOriginLibrary(item, FeatFields(OriginCatalog.Books.Feats));
                        else ShowOriginLibrary(item, BackgroundFields(OriginCatalog.Books.Backgrounds));
                    }
                    else if (_lastMenuIndex == 0)
                    {
                        if (item == "Монстр") ShowMonsterCreationChoice();
                        else if (item == "Персонаж") ShowHeroEditor(null);
                        else if (item == "Заклинание") ShowSpellEditor(null);
                        else if (item == "Магический предмет") ShowMagicItemEditor(null);
                        else if (item == "Снаряжение") ShowEquipmentEditor(null);
                        else if (item == "Предыстория") ShowBackgroundEditor(null);
                        else if (item == "Черта") ShowFeatEditor(null);
                        else if (item == "Раса") ShowRaceEditor(null);
                        else if (item == "Класс") ShowClassEditor(null);
                        else if (item == "Подкласс") ShowSubclassCollection(true);
                        else ShowEncounterEditor(null);
                    }
                    else if (item == "Монстр") ShowMonsterCollection();
                    else if (item == "Персонаж") ShowHeroCollection();
                    else if (item == "Заклинание") ShowSpellCollection();
                    else if (item == "Магический предмет") ShowMagicItemCollection();
                    else if (item == "Снаряжение") ShowEquipmentCollection();
                    else if (item == "Предыстория") ShowBackgroundCollection();
                    else if (item == "Черта") ShowFeatCollection();
                    else if (item == "Раса") ShowRaceCollection();
                    else if (item == "Класс") ShowClassCollection();
                    else if (item == "Подкласс") ShowSubclassCollection(false);
                    else ShowEncounterCollection();
                };
            }
            MenuPanel.Children.Add(button);
        }
    }

    private int _lastMenuIndex;

    private SolidColorBrush ThemeBrush(string key) => (SolidColorBrush)Resources[key]!;

    private void ApplyTheme()
    {
        var palette = _isLightTheme
            ? new Dictionary<string, string>
            {
                ["WindowBrush"] = "#F2F1ED", ["HeaderBrush"] = "#E6E4DD", ["CardBrush"] = "#FFFFFF",
                ["InputBrush"] = "#F7F7F4", ["RaisedBrush"] = "#ECEAE3", ["TextBrush"] = "#20232A",
                ["MutedBrush"] = "#676B74", ["InputTextBrush"] = "#20232A", ["BorderBrush"] = "#D2D0C9",
                ["AccentBrush"] = "#D7A54E", ["LabelBrush"] = "#3D4149", ["SummaryBrush"] = "#676B74",
                ["TempHpBrush"] = "#1F6FA8", ["TrackBrush"] = "#DEDCD5", ["RoundBrush"] = "#111111",
                ["SubtitleBrush"] = "#676B74"
            }
            : new Dictionary<string, string>
            {
                ["WindowBrush"] = "#10131B", ["HeaderBrush"] = "#151923", ["CardBrush"] = "#191E29",
                ["InputBrush"] = "#171B25", ["RaisedBrush"] = "#202633", ["TextBrush"] = "#E9E7E2",
                ["MutedBrush"] = "#9299A6", ["InputTextBrush"] = "#F2F0EA", ["BorderBrush"] = "#303746",
                ["AccentBrush"] = "#C69A53", ["LabelBrush"] = "#C7CAD1", ["SummaryBrush"] = "#C69A53",
                ["TempHpBrush"] = "#5BB5E8", ["TrackBrush"] = "#252B38", ["RoundBrush"] = "#FFFFFF",
                ["SubtitleBrush"] = "#8992A1"
            };

        palette["SheetPaper"] = _isLightTheme ? "#FCFAF2" : "#1C2330";
        palette["SheetBase"] = _isLightTheme ? "#F3ECDB" : "#141A25";
        palette["SheetAccent"] = _isLightTheme ? "#842F2B" : "#F2C885";
        palette["SheetLine"] = _isLightTheme ? "#AD9568" : "#65583F";
        palette["SheetMark"] = _isLightTheme ? "#F2DEAE" : "#53422D";
        // Открытые страницы сохраняют ссылки на кисти, в том числе в элементах, созданных из C#.
        foreach (var (key, value) in palette)
        {
            var color = Color.Parse(value);
            if (Resources.TryGetValue(key, out var resource) && resource is SolidColorBrush brush)
                brush.Color = color;
            else
                Resources[key] = new SolidColorBrush(color);
        }
        Background = ThemeBrush("WindowBrush");
        if (Application.Current is { } application)
            application.RequestedThemeVariant = _isLightTheme ? ThemeVariant.Light : ThemeVariant.Dark;
        ThemeButton.Content = _isLightTheme ? "☾" : "☀";
        ToolTip.SetTip(ThemeButton, _isLightTheme ? "Переключить на тёмную тему" : "Переключить на светлую тему");
    }

    private async Task ShowSettingsAsync()
    {
        var dialog = new AppDialog()
        {
            Title = "Настройки", Width = 740, Height = Math.Min(800, Bounds.Height * .9),
            Background = ThemeBrush("WindowBrush"),
            Foreground = ThemeBrush("TextBrush"), FontFamily = FontFamily
        };
        var page = new StackPanel { Spacing = 16, Margin = new Thickness(24) };
        dialog.Content = new ScrollViewer { Content = page };
        page.Children.Add(AutomationPanel());
#if !MOBILE
        var status = EditorNote();
        var pathText = new TextBlock { Text = _store.DataDirectory, TextWrapping = TextWrapping.Wrap };
        page.Children.Add(new TextBlock { Text = "Папка сохранения всех данных", FontWeight = FontWeight.SemiBold });
        page.Children.Add(pathText);
        page.Children.Add(ActionButton("📁 Выбрать папку…", async () =>
        {
            try
            {
                var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Папка данных D&D Encounters", AllowMultiple = false });
                var path = folders.FirstOrDefault()?.TryGetLocalPath();
                if (path is null || !dialog.IsVisible) return;
                _library = _store.OpenFolder(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                status.Text = $"Не удалось открыть папку. Прежняя библиотека осталась активной. {ex.Message}";
                return;
            }
            dialog.Close();
            ShowHome();
        }));
        page.Children.Add(status);
        page.Children.Add(Card("Важно", "Откроется библиотека из выбранной папки. Если папка пустая, коллекции будут пустыми. Данные прежней библиотеки останутся в её папке."));
        page.Children.Add(Card("Перенос библиотеки", "Скопируйте всю папку данных вместе с подпапкой images. Если старые карточки или сцены ещё ссылаются на внешние изображения, сохраните их перед переносом."));
#endif
        page.Children.Add(ActionButton("Закрыть", dialog.Close, true));
        await dialog.ShowDialog(this);
    }

    private void ShowHome()
    {
        var page = NewPage();
        page.Children.Add(Heading("Ваши приключения", "Создавайте монстров и собирайте боевые сцены."));
#if MOBILE
        var buttons = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
#else
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
#endif
        buttons.Children.Add(ActionButton("Создать монстра", ShowMonsterCreationChoice, primary: true));
        buttons.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null)));
        buttons.Children.Add(ActionButton("Коллекция монстров", () => ShowMonsterCollection()));
        buttons.Children.Add(ActionButton("Создать героя", () => ShowHeroEditor(null)));
        buttons.Children.Add(ActionButton("Коллекция героев", ShowHeroCollection));
        buttons.Children.Add(ActionButton("Энкаунтеры", () => ShowEncounterCollection()));
        page.Children.Add(buttons);
        page.Children.Add(Card(
            $"В коллекции: {_monsters.Count} монстров · {_encounters.Count} энкаунтеров · {_heroes.Count} героев · {_library.Spells.Count} заклинаний · {_library.MagicItems.Count} магических предметов\nСнаряжение · {_library.Equipment.Count} · {_library.Backgrounds.Count} предысторий · {_library.Feats.Count} черт · {_library.Races.Count} рас · {_library.Classes.Count} классов",
            "Все изменения сохраняются локально в папке данных приложения."));
        if (_store.LoadWarnings.Count > 0)
            page.Children.Add(new TextBlock { Text = string.Join(Environment.NewLine, _store.LoadWarnings), Foreground = Brush.Parse("#E58C7A"), TextWrapping = TextWrapping.Wrap });
        var missingImages = _store.MissingImages;
        if (missingImages.Length > 0)
            page.Children.Add(new TextBlock
            {
                Text = $"Не удалось сохранить в библиотеке часть изображений ({missingImages.Length}). Пути сохранены. Перед переносом проверьте файлы.\n" +
                    string.Join(Environment.NewLine, missingImages),
                Foreground = Brush.Parse("#E58C7A"),
                TextWrapping = TextWrapping.Wrap
            });
        SetPage(page, ScreenLevel.Home);
    }

    private void AddTemplateList<T>(StackPanel page, string title, CollectionFields<T> fields,
        Func<T,string> label, Action<T?> create) where T : class
    {
        page.Children.Add(Heading(title, "Начните с нуля или выберите основу из списка. Оригинал сохранится."));
        page.Children.Add(ActionButton("Создать с нуля", () => create(null), primary: true));
        AddCollection(page, fields, new(), (item, _) =>
        {
            var button = ActionButton(label(item), () => create(item));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            return button;
        }, () => Card("Нет подходящих записей", "Измените фильтры или начните с нуля."));
    }

    private void ShowMonsterCreationChoice()
    {
        var page = NewPage();
        AddTemplateList(page, "Создание монстра", MonsterFields(_monsters),
            monster => $"{monster.Name} · Опасность {monster.ChallengeRating}",
            monster => ShowMonsterEditor(monster == null ? null : CloneMonster(monster)));
        SetPage(page);
    }
}
