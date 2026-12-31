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
    private void RememberScreen(ScreenLevel level)
    {
        foreach (var key in _screens.Keys.Where(k => k > level).ToArray()) _screens.Remove(key);
        _level = level;
        CaptureScreen();
    }

    private void CaptureScreen()
    {
        var sheetBattle = _sheetBattle;
        var shown = _shownHero;
        var sheetTab = _battleSheetTab;
        var content = ContentHost.Content;
        var scroll = _pageScroll;
        var status = _status;
        var refresh = _refreshSheet;
        var editing = _editingSheet;
        var hints = _challengeHints;
        _screens[_level] = () =>
        {
            _sheetBattle = sheetBattle;
            _shownHero = shown;
            _battleSheetTab = sheetTab;
            ContentHost.Content = content;
            _pageScroll = scroll;
            _pageScrollOffset = scroll?.Offset ?? default;
            _status = status;
            _refreshSheet = refresh;
            _editingSheet = editing;
            _challengeHints = hints;
        };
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
        if (!forward && _sheetBattle is {} battle)
        {
            ShowCombat(battle);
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
        return true;
    }

#if MOBILE
    private void SetupMobileNavigation()
    {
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

        // До завершения касания разрешаем ScrollViewer распознать прокрутку.
        TextBox? pendingInput = null;
        Point inputStart = default;
        void ReleaseInput(bool tap)
        {
            if (pendingInput is not { } box) return;
            pendingInput = null;
            box.SetCurrentValue(FocusableProperty, true);
            if (tap && box.IsEffectivelyVisible) box.Focus();
        }
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            ReleaseInput(false);
            if (e.Pointer.Type != PointerType.Touch || e.Source is not Visual source ||
                source.GetSelfAndVisualAncestors().OfType<TextBox>().FirstOrDefault() is not { Focusable: true, IsFocused: false } box) return;
            pendingInput = box;
            inputStart = e.GetPosition(this);
            box.SetCurrentValue(FocusableProperty, false);
        }, RoutingStrategies.Tunnel, true);
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (pendingInput != null && ((Vector)(e.GetPosition(this) - inputStart)).Length > 8) ReleaseInput(false);
        }, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, (_, e) =>
            ReleaseInput(((Vector)(e.GetPosition(this) - inputStart)).Length <= 8), RoutingStrategies.Tunnel, true);
        AddHandler(PointerCaptureLostEvent, (_, _) => ReleaseInput(false), RoutingStrategies.Bubble, true);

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
