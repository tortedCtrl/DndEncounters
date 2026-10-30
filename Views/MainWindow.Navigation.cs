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
    private int _openMenu = -1;
    private bool _isLightTheme = true;
    private static readonly string[] MenuNames = ["Создание", "Коллекция", "Библиотека"];

    private static readonly string[][] MenuItems =
    [
        ["Монстр", "Персонаж", "Энкаунтер", "Магический предмет", "Предыстория",
            "Черта", "Раса", "Заклинание", "Класс", "Подкласс", "Кампания"],
        ["Монстр", "Персонаж", "Энкаунтер", "Магический предмет", "Предыстория",
            "Черта", "Раса", "Заклинание", "Класс", "Подкласс", "Кампания"],
        ["Бестиарий", "Список заклинаний", "Магические предметы", "Черты", "Расы", "Классы"]
    ];

    private void BuildNavigation()
    {
        NavigationPanel.Children.Clear();
        var settingsButton = new Button { Content = "⚙", Classes = { "quiet" }, Width = 54, MinWidth = 40, Height = 44 };
        ToolTip.SetTip(settingsButton, "Настройки");
        settingsButton.Click += async (_, _) => await ShowSettingsAsync();
        NavigationPanel.Children.Add(settingsButton);
        var homeButton = new Button { Content = "Главная", Classes = { "nav", "home" } };
        homeButton.Click += (_, _) =>
        {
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
                0 => item is "Монстр" or "Персонаж" or "Энкаунтер",
                1 => item is "Монстр" or "Персонаж" or "Энкаунтер",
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
                    _openMenu = -1;
                    BuildMenu();
                    if (_lastMenuIndex == 0)
                    {
                        if (item == "Монстр") ShowMonsterCreationChoice();
                        else if (item == "Персонаж") ShowHeroEditor(null);
                        else ShowEncounterEditor(null);
                    }
                    else if (item == "Монстр") ShowMonsterCollection();
                    else if (item == "Персонаж") ShowHeroCollection();
                    else ShowEncounterCollection();
                };
            }
            MenuPanel.Children.Add(button);
        }
    }

    private int _lastMenuIndex;

    private void ToggleTheme()
    {
        _isLightTheme = !_isLightTheme;
        ApplyTheme();
        _store.Configure(theme: _isLightTheme ? "light" : "dark");
    }

    private void ApplyTheme()
    {
        var palette = _isLightTheme
            ? new Dictionary<string, string>
            {
                ["WindowBrush"] = "#F2F1ED", ["HeaderBrush"] = "#E6E4DD", ["CardBrush"] = "#FFFFFF",
                ["InputBrush"] = "#F7F7F4", ["RaisedBrush"] = "#ECEAE3", ["TextBrush"] = "#20232A",
                ["MutedBrush"] = "#676B74", ["InputTextBrush"] = "#20232A", ["BorderBrush"] = "#D2D0C9",
                ["AccentBrush"] = "#D7A54E"
            }
            : new Dictionary<string, string>
            {
                ["WindowBrush"] = "#10131B", ["HeaderBrush"] = "#151923", ["CardBrush"] = "#191E29",
                ["InputBrush"] = "#171B25", ["RaisedBrush"] = "#202633", ["TextBrush"] = "#E9E7E2",
                ["MutedBrush"] = "#9299A6", ["InputTextBrush"] = "#F2F0EA", ["BorderBrush"] = "#303746",
                ["AccentBrush"] = "#C69A53"
            };

        foreach (var entry in palette)
            Resources[entry.Key] = Brush.Parse(entry.Value);
        Background = Brush.Parse(palette["WindowBrush"]);
        if (Application.Current is { } application)
            application.RequestedThemeVariant = _isLightTheme ? ThemeVariant.Light : ThemeVariant.Dark;
        ThemeButton.Content = _isLightTheme ? "☾" : "☀";
        ToolTip.SetTip(ThemeButton, _isLightTheme ? "Переключить на тёмную тему" : "Переключить на светлую тему");
    }

    private async Task ShowSettingsAsync()
    {
        var page = NewPage();
        page.Children.Add(Heading("Настройки", "Настройка папки хранения данных приложения."));
        var pathText = new TextBlock { Text = _store.DataDirectory, TextWrapping = TextWrapping.Wrap };
        page.Children.Add(new TextBlock { Text = "Папка сохранения всех данных", FontWeight = FontWeight.SemiBold });
        page.Children.Add(pathText);
        page.Children.Add(ActionButton("📁 Выбрать папку…", async () =>
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Папка данных D&D Encounters", AllowMultiple = false });
            var path = folders.FirstOrDefault()?.TryGetLocalPath();
            if (path is null) return;
            try
            {
                Directory.CreateDirectory(path);
                _store.Configure(dataDirectory: path);
                pathText.Text = _store.DataDirectory;
                ShowStatus("Папка данных изменена. Новые данные будут сохраняться в выбранное место.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { ShowStatus($"Не удалось выбрать папку: {ex.Message}", isError: true); }
        }));

        page.Children.Add(Card("Важно", "При смене папки данные автоматически не перемещаются. Чтобы перенести библиотеку, скопируйте JSON-файлы из старой папки в новую."));
        SetPage(page);
    }

    private void ShowHome()
    {
        var page = NewPage();
        page.Children.Add(Heading("Ваши приключения", "Создавайте монстров и собирайте боевые сцены."));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        buttons.Children.Add(ActionButton("Создать монстра", ShowMonsterCreationChoice, primary: true));
        buttons.Children.Add(ActionButton("Создать энкаунтер", () => ShowEncounterEditor(null)));
        buttons.Children.Add(ActionButton("Коллекция монстров", () => ShowMonsterCollection()));
        buttons.Children.Add(ActionButton("Создать героя", () => ShowHeroEditor(null)));
        buttons.Children.Add(ActionButton("Коллекция героев", ShowHeroCollection));
        buttons.Children.Add(ActionButton("Энкаунтеры", () => ShowEncounterCollection()));
        page.Children.Add(buttons);
        page.Children.Add(Card(
            $"В коллекции: {_monsters.Count} монстров · {_encounters.Count} энкаунтеров · {_heroes.Count} героев",
            "Все изменения сохраняются локально в папке данных приложения."));
        if (_startupError is not null)
            page.Children.Add(new TextBlock { Text = _startupError, Foreground = Brush.Parse("#E58C7A"), TextWrapping = TextWrapping.Wrap });
        SetPage(page);
    }

    private void ShowMonsterCreationChoice()
    {
        var page = NewPage();
        page.Children.Add(Heading("Создание монстра", "Начните с пустой формы или возьмите за основу монстра из коллекции."));
        page.Children.Add(ActionButton("Создать с нуля", () => ShowMonsterEditor(null), primary: true));
        if (_monsters.Count == 0)
        {
            page.Children.Add(Card("Коллекция пока пуста", "Создайте первого монстра с нуля."));
        }
        else
        {
            var selector = Select(_monsters.Select(monster => $"{monster.Name} · опасность {monster.ChallengeRating}"),
                "Выберите монстра для копирования");
            page.Children.Add(selector);
            page.Children.Add(ActionButton("Создать на основе выбранного", () =>
            {
                if (selector.SelectedIndex < 0 || selector.SelectedIndex >= _monsters.Count)
                {
                    ShowStatus("Выберите монстра из списка.", isError: true);
                    return;
                }
                ShowMonsterEditor(CloneMonster(_monsters[selector.SelectedIndex]));
            }));
        }
        _status = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        page.Children.Add(_status);
        SetPage(page);
    }
}
