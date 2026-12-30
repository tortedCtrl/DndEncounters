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

public partial class MainWindow : UserControl
{
    private IStorageProvider StorageProvider => TopLevel.GetTopLevel(this)!.StorageProvider;
    private double ScreenScale => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
    internal Grid DialogHost => RootGrid;
    private Library _library = new AppDataStore().LoadLibrary();
    private AppDataStore _store => _library.Store;
    private List<Monster> _monsters => _library.Monsters;
    private List<Hero> _heroes => _library.Heroes;
    private List<Encounter> _encounters => _library.Encounters;
    private List<string> _pendingImages = [];

    public MainWindow()
    {
        InitializeComponent();
        ClearInputOnBackground(this);
        _isLightTheme = _store.Theme.Equals("light", StringComparison.OrdinalIgnoreCase);
        ApplyTheme();
        ThemeButton.Click += (_, _) => ToggleTheme();
        ImportButton.Click += async (_, _) => await ImportCards();
        DetachedFromVisualTree += (_, _) => EndThemeTransition();
#if MOBILE
        Brand.IsVisible = false;
        Header.Padding = new Thickness(6, 4);
        MenuPanel.Margin = new Thickness(0, 4, 0, 0);
        MenuPanel.ItemSpacing = 4;
        MenuPanel.LineSpacing = 4;
        NavigationPanel.Spacing = 2;
        NavigationPanel.HorizontalAlignment = HorizontalAlignment.Left;
        var navigation = (Grid)NavigationPanel.Parent!;
        navigation.Children.Remove(NavigationPanel);
        var scroll = new ScrollViewer
        {
            Content = NavigationPanel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(scroll, 1);
        navigation.Children.Add(scroll);
#endif

        // Запоминаем момент последнего ввода с клавиатуры: только в этот момент
        // поле ввода может прокручивать страницу вслед за кареткой.
        AddHandler(KeyDownEvent, new EventHandler<KeyEventArgs>((_, _) => _lastTypingTick = Environment.TickCount64),
            Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(TextInputEvent, new EventHandler<TextInputEventArgs>((_, _) => _lastTypingTick = Environment.TickCount64),
            Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);

        // Боковая панель боя: кнопка открывает, затемнение / крестик / Esc закрывают.
        SideHeroButton.Click += (_, _) => SetSidePanel(_sideOpen == "heroes" ? null : "heroes");
        SideMonsterButton.Click += (_, _) => SetSidePanel(_sideOpen == "monsters" ? null : "monsters");
        SidePanelCloseButton.Click += (_, _) => SetSidePanel(null);
        SidePanelDim.PointerPressed += (_, _) => SetSidePanel(null);
        AddHandler(KeyDownEvent, new EventHandler<KeyEventArgs>((_, e) =>
        {
            if (e.Key == Key.Escape && _sideOpen is not null)
            {
                SetSidePanel(null);
                e.Handled = true;
            }
        }));
        DisableAutoScrollToFocus(SidePanelScroll, _sideHeroPanel);
        DisableAutoScrollToFocus(SidePanelScroll, _sideMonsterPanel);

        BuildNavigation();
#if MOBILE
        SetupMobileNavigation();
#endif
        ShowHome();

    }

#if !MOBILE
    internal Window CreateDesktopWindow()
    {
        var window = new Window
        {
            Title = "D&D Encounters", Content = this,
            Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://DndEncounters/icon.ico"))),
            Width = 1280, Height = 900, MinWidth = 900, MinHeight = 650,
            WindowState = WindowState.Maximized
        };
        SetupDesktopNavigation(window);
        window.Closing += (_, e) => { if (BlockSheetExit()) e.Cancel = true; };
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property != Window.WindowStateProperty)
                return;
            if (window.WindowState == WindowState.Minimized)
                _wasMinimized = true;
            else if (_wasMinimized)
            {
                _wasMinimized = false;
                RestoreScrollPositions();
            }
        };
        return window;
    }
#endif
}
