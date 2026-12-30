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
                if (target is TextBox)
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

    private StackPanel NewPage()
    {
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

    private void SetPage(StackPanel page) => ContentHost.Content = page.Tag as Control ?? page;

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
