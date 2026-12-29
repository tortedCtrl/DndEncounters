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
    private Library _library = new AppDataStore().LoadLibrary();
    private AppDataStore _store => _library.Store;
    private List<Monster> _monsters => _library.Monsters;
    private List<Hero> _heroes => _library.Heroes;
    private List<Encounter> _encounters => _library.Encounters;
    private List<string> _pendingImages = [];

    public MainWindow()
    {
        InitializeComponent();
        WindowState = WindowState.Maximized;
        _isLightTheme = _store.Theme.Equals("light", StringComparison.OrdinalIgnoreCase);
        ApplyTheme();
        ThemeButton.Click += (_, _) => ToggleTheme();
        Closing += (_,e) => { if (BlockSheetExit()) e.Cancel = true; };
        Closed += (_, _) => EndThemeTransition();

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
        ShowHome();

        // Сохраняем положение прокрутки при сворачивании и разворачивании окна.
        PropertyChanged += (_, e) =>
        {
            if (e.Property != WindowStateProperty)
                return;
            if (WindowState == WindowState.Minimized)
                _wasMinimized = true;
            else if (_wasMinimized)
            {
                _wasMinimized = false;
                RestoreScrollPositions();
            }
        };
    }
}
