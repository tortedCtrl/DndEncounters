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
    private readonly AppDataStore _store = new();
    private List<Monster> _monsters = [];
    private List<Hero> _heroes = [];
    private List<Encounter> _encounters = [];
    private List<string> _pendingImages = [];
    private string? _startupError;

    public MainWindow()
    {
        InitializeComponent();
        WindowState = WindowState.Maximized;
        _isLightTheme = _store.Theme.Equals("light", StringComparison.OrdinalIgnoreCase);
        ApplyTheme();
        ThemeButton.Click += (_, _) => { _isLightTheme = !_isLightTheme; ApplyTheme(); _store.Configure(theme: _isLightTheme ? "light" : "dark"); };
        try
        {
            _monsters = _store.Load<Monster>("monsters.json");
            _heroes = _store.Load<Hero>("heroes.json");
            _encounters = _store.Load<Encounter>("encounters.json");
            _encounterEditorHeroIds = _store.Load<Guid>("encounter_editor_heroes.json").ToHashSet();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _startupError = $"Не удалось загрузить данные: {exception.Message}";
        }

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
