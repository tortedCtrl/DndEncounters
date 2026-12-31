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

    private Grid? _drawer;
    private Action? _dismissDrawer;
    private readonly List<Border> _sections = new();
    private readonly List<Button> _sectionButtons = new();

    private Button MenuToggle()
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5 };
        for (int i = 0; i < 3; i++)
            lines.Children.Add(new Border { Width = 23, Height = 2, Background = ThemeBrush("TextBrush") });
        var button = new Button { Content = lines, Classes = { "quiet" }, Width = 46, Height = 44,
            Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center };
        Avalonia.Automation.AutomationProperties.SetName(button, "Меню");
        button.Click += (_, _) =>
        {
            if (_drawer != null) _dismissDrawer?.Invoke();
            else if (!BlockSheetExit()) OpenNavigation();
        };
        return button;
    }

    private void BuildNavigation() => NavigationPanel.Children.Add(MenuToggle());

    private Button MenuEntry(string title, bool nested = false)
    {
        return new Button { Content = title, Classes = { "quiet" }, FontSize = nested ? 15 : 18,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = nested ? Brushes.Transparent : ThemeBrush("RaisedBrush"),
            BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center,
            MinHeight = nested ? 40 : 48, Padding = new Thickness(14, 6) };
    }

    private void OpenNavigation()
    {
        var toggle = MenuToggle();
        var home = MenuEntry("Главная");
        home.Click += (_, _) => { CloseNavigation(); ShowHome(); };
        var menu = new StackPanel { Spacing = 3, Children = { home } };
        for (int i = 0; i < MenuNames.Length; i++)
        {
            int index = i;
            var button = MenuEntry(MenuNames[i] + "   ▸");
            button.Click += (_, _) => ExpandSection(_openMenu == index ? -1 : index);
            var section = new Border { Margin = new Thickness(21,0,0,0), Padding = new Thickness(9,0,0,0),
                BorderBrush = ThemeBrush("AccentBrush"), BorderThickness = new Thickness(1,0,0,0),
                ClipToBounds = true, Height = 0, IsVisible = false };
            _sections.Add(section);
            _sectionButtons.Add(button);
            menu.Children.Add(button);
            menu.Children.Add(section);
        }
        var settings = MenuEntry("Настройки");
        settings.Click += async (_, _) => { CloseNavigation(); await ShowSettingsAsync(); };
        menu.Children.Add(settings);
        var scroll = new ScrollViewer { Content = menu, Margin = new Thickness(0,10,0,0) };
        Grid.SetRow(scroll, 1);
        var panel = new Border { Background = ThemeBrush("HeaderBrush"),
#if MOBILE
            Padding = new Thickness(6,4),
#else
            Padding = new Thickness(24,12), Width = 350, HorizontalAlignment = HorizontalAlignment.Left,
#endif
            Child = new Grid { RowDefinitions = new("Auto,*"), Children = { toggle, scroll } } };
        var dim = new Border { Background = Brush.Parse("#85000000") };
        dim.PointerPressed += (_, _) => _dismissDrawer?.Invoke();
        var overlay = new Grid { Children = { dim, panel } };
        Grid.SetRowSpan(overlay, 2);
        _drawer = overlay;
        RootGrid.Children.Add(overlay);
        ContentHost.IsEnabled = Header.IsEnabled = false;
        var blur = new BlurEffect();
        ContentHost.Effect = blur;
        toggle.Focus();
        UpdateArrows();
        var slide = new TranslateTransform();
#if !MOBILE
        panel.RenderTransform = slide;
#endif
        void Frame(double t)
        {
            overlay.Opacity = t;
            blur.Radius = 6 * t;
#if !MOBILE
            slide.X = -panel.Width * (1-t);
#endif
        }
        void Animate(bool closing)
        {
            double from = overlay.Opacity;
            long start = Environment.TickCount64;
            DispatcherTimer.Run(() =>
            {
                if (_drawer != overlay || (!closing && _dismissDrawer == null)) return false;
                double t = Math.Min(1, (Environment.TickCount64 - start) / (closing ? 160d : 240d));
                Frame(closing ? from * (1 - t * t) : 1 - Math.Pow(1-t,3));
                if (closing && t >= 1) CloseNavigation();
                return t < 1;
            }, TimeSpan.FromMilliseconds(16));
        }
        _dismissDrawer = () =>
        {
            _dismissDrawer = null;
            overlay.IsHitTestVisible = false;
            Animate(true);
        };
        overlay.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return;
            e.Handled = true;
            _dismissDrawer?.Invoke();
        };
        Frame(0);
        Animate(false);
    }

    private void CloseNavigation()
    {
        if (_drawer == null) return;
        RootGrid.Children.Remove(_drawer);
        _drawer = null;
        _dismissDrawer = null;
        _openMenu = -1;
        _sections.Clear();
        _sectionButtons.Clear();
        ContentHost.Effect = null;
        ContentHost.IsEnabled = Header.IsEnabled = true;
        NavigationPanel.Children[0].Focus();
        UpdateArrows();
    }

    private void ExpandSection(int index)
    {
        _openMenu = index;
        for (int i = 0; i < _sections.Count; i++)
        {
            var section = _sections[i];
            bool open = i == index;
            _sectionButtons[i].Content = MenuNames[i] + (open ? "   ▾" : "   ▸");
            if (!open && !section.IsVisible) continue;
            section.Child ??= SectionItems(i);
            section.IsVisible = true;
            section.IsEnabled = open;
            section.Child.Measure(new Size(280, double.PositiveInfinity));
            double target = open ? section.Child.DesiredSize.Height : 0;
            double from = section.Height;
            var start = Environment.TickCount64;
            DispatcherTimer.Run(() =>
            {
                if (index != _openMenu || !_sections.Contains(section)) return false;
                double t = Math.Min(1, (Environment.TickCount64-start)/210d);
                section.Height = target + (from-target)*Math.Pow(1-t,3);
                if (t >= 1) section.IsVisible = open;
                return t < 1;
            }, TimeSpan.FromMilliseconds(16));
        }
    }

    private StackPanel SectionItems(int group)
    {
        var items = new StackPanel();
        foreach (var item in MenuItems[group])
        {
            var available = group switch
            {
                0 or 1 => item is "Монстр" or "Персонаж" or "Энкаунтер" or "Заклинание" or "Снаряжение" or "Магический предмет"
                    or "Предыстория" or "Черта" or "Раса" or "Класс" or "Подкласс",
                2 => item is "Магические предметы" or "Бестиарий" or "Список заклинаний" or "Снаряжение" or "Классы" or "Черты" or "Расы" or "Предыстории",
                _ => false
            };
            var button = MenuEntry(item, true);
            button.IsEnabled = available;
            if (available)
            {
                button.Click += (_, _) =>
                {
                    if (BlockSheetExit()) return;
                    CloseNavigation();
                    // Создание из главного меню не наследует открытый ранее лист.
                    if (group == 0)
                    {
                        _screens.Remove(ScreenLevel.Sheet);
                        _screens.Remove(ScreenLevel.Catalog);
                    }
                    if (group == 2)
                    {
                        if (item == "Бестиарий") ShowBestiary();
                        else if (item == "Магические предметы") ShowMagicItemLibrary();
                        else if (item == "Список заклинаний") ShowSpellLibrary();
                        else if (item == "Снаряжение") ShowEquipmentLibrary();
                        else if (item == "Классы") ShowClassLibrary();
                        else if (item == "Расы") ShowRaceLibrary();
                        else if (item == "Черты") ShowOriginLibrary(item, FeatFields(OriginCatalog.Books.Feats));
                        else ShowOriginLibrary(item, BackgroundFields(OriginCatalog.Books.Backgrounds));
                    }
                    else if (group == 0)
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
            items.Children.Add(button);
        }
        return items;
    }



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
        AddHomeCards(page);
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
        }, () => Card("Нет подходящих записей", "Измените фильтры или начните с нуля."), batchSize: typeof(T) == typeof(Monster) ? 80 : null);
    }

    private void ShowMonsterCreationChoice()
    {
        var page = NewPage();
        AddTemplateList(page, "Создание монстра", BestiaryFields(_monsters.Concat(Bestiary2014.Cards)),
            monster => $"{monster.Name} · Опасность {monster.ChallengeRating} · {(_monsters.Contains(monster) ? "Мои монстры" : monster.Source)}",
            monster => ShowMonsterEditor(monster == null ? null : CloneMonster(monster)));
        SetPage(page);
    }
}
