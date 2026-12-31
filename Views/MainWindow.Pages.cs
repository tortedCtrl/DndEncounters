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
    private ScrollViewer? _pageScroll;
    private Vector _pageScrollOffset;
    private ScrollViewer? _combatScroll;
    private Vector _combatScrollOffset;
    private bool _wasMinimized = false;
    private long _lastTypingTick;
    private TextBlock? _status;

    internal static void ClearInputOnBackground(Control root)
    {
        root.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.Source is not Visual source || !e.GetCurrentPoint(root).Properties.IsLeftButtonPressed) return;
            var focus = TopLevel.GetTopLevel(root)?.FocusManager;
            if (focus?.GetFocusedElement() is not TextBox) return;
            if (source.GetSelfAndVisualAncestors().Any(v => v is TextBox or Button or ComboBox or
                Avalonia.Controls.Primitives.RangeBase or Avalonia.Controls.Primitives.Thumb)) return;
            focus.ClearFocus();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void RestoreScrollPositions()
    {
        void Apply()
        {
            if (_pageScroll is { } page)
                page.Offset = _pageScrollOffset;
            if (_combatScroll is { } combat)
                combat.Offset = _combatScrollOffset;
        }

        // Раскладка после разворачивания занимает несколько проходов, поэтому применяем несколько раз.
        Avalonia.Threading.Dispatcher.UIThread.Post(Apply, Avalonia.Threading.DispatcherPriority.Background);
        DispatcherTimer.RunOnce(Apply, TimeSpan.FromMilliseconds(150));
        DispatcherTimer.RunOnce(Apply, TimeSpan.FromMilliseconds(400));
    }

    /// <summary>
    /// Отключает автоматическую прокрутку к активному полю ввода (при прокрутке,
    /// сворачивании/разворачивании окна, возврате фокуса). Во время набора текста
    /// страница по-прежнему следует за кареткой.
    /// </summary>
    private void DisableAutoScrollToFocus(ScrollViewer scroll, Control content)
    {
        scroll.BringIntoViewOnFocusChange = false;
        content.AddHandler(Control.RequestBringIntoViewEvent, new EventHandler<RequestBringIntoViewEventArgs>((_, e) =>
        {
            if (Environment.TickCount64 - _lastTypingTick < 500)
                return;
            var target = e.TargetObject as Avalonia.Visual;
            while (target is not null)
            {
                if (target is TextBox or ComboBox)
                {
                    e.Handled = true;
                    return;
                }
                target = target.GetVisualParent();
            }
        }));
    }

    private bool IsPureScroll(ScrollChangedEventArgs e) =>
        !_wasMinimized && e.ViewportDelta.X == 0 && e.ViewportDelta.Y == 0;

    private StackPanel NewPage(bool sheet = false)
    {
        if (!sheet) _sheetBattle = null;
        _refreshSheet = null;
        _status = null;
        _sideStatus = null;
        _sideStatus2 = null;
        _combatPageShown = false;
        _combatPagePanel = null;
        SetSidePanel(null);
        SidePanelOverlay.IsVisible = false;
        _challengeHints = null;
        var page = new StackPanel
        {
            MaxWidth = 1080,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 20,
#if MOBILE
            Margin = new Thickness(10, 8, 10, 16)
#else
            Margin = new Thickness(32, 28, 32, 40)
#endif
        };
        var scroll = new ScrollViewer
        {
#if MOBILE
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
#else
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
#endif
            Content = page
        };
#if MOBILE
        void FitPage() => page.Width = Math.Max(0, scroll.Bounds.Width - page.Margin.Left - page.Margin.Right);
        scroll.SizeChanged += (_, _) => FitPage();
#endif
        DisableAutoScrollToFocus(scroll, page);
        _pageScroll = scroll;
        _pageScrollOffset = default;
        _combatScroll = null;
        _combatScrollOffset = default;
        scroll.ScrollChanged += (_, e) =>
        {
            if (IsPureScroll(e))
                _pageScrollOffset = scroll.Offset;
        };
        return PageStackProxy(page, scroll);
    }

    private enum ScreenLevel { Home, Catalog, Sheet, Editor }

    private void SetPage(StackPanel page, ScreenLevel level = ScreenLevel.Editor) =>
        ShowScreen(page.Tag as Control ?? page, level);

    private void ShowScreen(Control content, ScreenLevel level)
    {
        ContentHost.Content = content;
        RememberScreen(level);
    }

    private static StackPanel PageStackProxy(StackPanel panel, Control scroll)
    {
        panel.Tag = scroll;
        return panel;
    }

    private void ShowStatus(string message, bool isError = false)
    {
        foreach (var sideStatus in new[] { _sideStatus, _sideStatus2 })
        {
            if (sideStatus is null || _sideOpen is null)
                continue;
            sideStatus.Text = message;
            sideStatus.Foreground = Brush.Parse(isError ? "#E58C7A" : "#9ACB9A");
            sideStatus.IsVisible = true;
        }
        if (_status is null)
            return;
        _status.Text = message;
        _status.Foreground = Brush.Parse(isError ? "#E58C7A" : "#9ACB9A");
        _status.IsVisible = true;
    }
}
