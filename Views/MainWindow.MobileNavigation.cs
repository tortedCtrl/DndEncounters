using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace DndEncounters;

public partial class MainWindow
{
    private readonly SortedDictionary<ScreenLevel, Action> _screens = new();
    private ScreenLevel _level;
#if MOBILE
    private readonly Button _back = NavigationArrow("←", "Назад");
    private readonly Button _forward = NavigationArrow("→", "Вперёд");

    private static Button NavigationArrow(string text, string name)
    {
        var button = new Button { Content = text, Classes = { "quiet" }, Width = 44, Height = 44, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center, Padding = new Thickness(0) };
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        return button;
    }

#endif
    private void RememberScreen(ScreenLevel level)
    {
        foreach (var key in _screens.Keys.Where(k => k > level).ToArray()) _screens.Remove(key);
        _level = level;
        CaptureScreen();
        UpdateArrows();
    }

    private void CaptureScreen()
    {
        var content = ContentHost.Content;
        var scroll = _pageScroll;
        var status = _status;
        var refresh = _refreshSheet;
        var editing = _editingSheet;
        var hints = _challengeHints;
        _screens[_level] = () =>
        {
            ContentHost.Content = content;
            _pageScroll = scroll;
            _pageScrollOffset = scroll?.Offset ?? default;
            _status = status;
            _refreshSheet = refresh;
            _editingSheet = editing;
            _challengeHints = hints;
        };
    }

    private void UpdateArrows()
    {
#if MOBILE
        _back.IsEnabled = _screens.Keys.Any(k => k < _level) || _drawer != null;
        _forward.IsEnabled = _screens.Keys.Any(k => k > _level);
#endif
    }

    private bool NavigateHistory(bool forward)
    {
#if MOBILE
        if (RootGrid.Children.OfType<AppDialog>().LastOrDefault() is { } dialog)
        {
            if (!forward) dialog.Close();
            return true;
        }
#endif
        if (_sideOpen != null) { SetSidePanel(null); return true; }
        if (_drawer != null)
        {
            if (_openMenu >= 0) ExpandSection(-1);
            else _dismissDrawer?.Invoke();
            return true;
        }
        if (!forward && ContentHost.Content is TabControl { SelectedIndex: > 0 } tabs)
        {
            tabs.SelectedIndex = 0;
            return true;
        }
        var keys = _screens.Keys.ToList();
        var next = keys.IndexOf(_level) + (forward ? 1 : -1);
        if (next < 0 || next >= keys.Count) return false;
        TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
        CaptureScreen();
        if (_combatPageShown)
        {
            _screens.Remove(_level);
            _combatPageShown = false;
            _combatScroll = null;
            SidePanelOverlay.IsVisible = false;
        }
        _level = keys[next];
        _screens[_level]();
        UpdateArrows();
        return true;
    }

#if MOBILE
    private void SetupMobileNavigation()
    {
        NavigationPanel.Children.Add(_back);
        NavigationPanel.Children.Add(_forward);
        _back.Click += (_, _) => NavigateHistory(false);
        _forward.Click += (_, _) => NavigateHistory(true);
        TopLevel? host = null;
        void Back(object? sender, RoutedEventArgs e) => e.Handled = NavigateHistory(false);
        AttachedToVisualTree += (_, _) =>
        {
            host = TopLevel.GetTopLevel(this);
            if (host != null) host.BackRequested += Back;
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (host != null) host.BackRequested -= Back;
            host = null;
        };

        IPointer? touch = null;
        Point start = default;
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            touch = null;
            if (e.Pointer.Type != PointerType.Touch || !e.Pointer.IsPrimary) return;
            start = e.GetPosition(this);
            if (start.X > 40 && start.X < Bounds.Width - 40) return;
            if (e.Source is Visual v && v.GetSelfAndVisualAncestors().Any(x => x is TextBox or Slider or SelectableTextBlock)) return;
            touch = e.Pointer;
        }, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (touch != e.Pointer) return;
            touch = null;
            var delta = e.GetPosition(this) - start;
            bool forward = start.X > Bounds.Width / 2;
            if ((forward ? -delta.X : delta.X) < 70 || Math.Abs(delta.X) < Math.Abs(delta.Y) * 2) return;
            e.Handled = NavigateHistory(forward);
        }, RoutingStrategies.Tunnel, true);
    }
#else
    private void SetupDesktopNavigation(Window window)
    {
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
                e.Handled = NavigateHistory(false);
        };
        window.AddHandler(PointerPressedEvent, (_, e) =>
        {
            var kind = e.GetCurrentPoint(window).Properties.PointerUpdateKind;
            if (kind is PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed)
                e.Handled = NavigateHistory(kind == PointerUpdateKind.XButton2Pressed);
        }, RoutingStrategies.Tunnel);
    }
#endif
}
