using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Threading.Tasks;

namespace DndEncounters;

#if MOBILE
internal sealed class AppDialog : ContentControl
{
    private readonly TaskCompletionSource<object?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string? Title { get; set; }
    public bool CanResize { get; set; }
    public event EventHandler? Opened;

    public void Close(object? result) => _result.TrySetResult(result);
    public void Close() => Close(null);

    public async Task<T> ShowDialog<T>(MainWindow host)
    {
        var result = await ShowDialog(host);
        return result is T value ? value : default!;
    }

    public async Task<object?> ShowDialog(MainWindow host, Window? owner = null)
    {
        var body = Content;
        Content = null;
        Width = Height = double.NaN;
        MinWidth = MinHeight = 0;
        MaxHeight = double.PositiveInfinity;
        Background ??= host.Background;
        Foreground ??= host.Foreground;
        FontFamily = host.FontFamily;
        var header = new DockPanel { Margin = new Thickness(10, 4) };
        var dismiss = new Button { Content = "✕", IsCancel = true };
        dismiss.Click += (_, _) => Close();
        DockPanel.SetDock(dismiss, Dock.Right);
        header.Children.Add(dismiss);
        header.Children.Add(new TextBlock { Text = Title, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        var panel = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        panel.Children.Add(body is Control control && control is Grid or ScrollViewer
            ? control
            : new ScrollViewer { Content = body });
        Content = panel;
        Grid.SetRowSpan(this, 2);
        var root = host.DialogHost;
        var previous = root.Children.Where(c => c.IsEnabled).ToArray();
        foreach (var child in previous) child.IsEnabled = false;
        root.Children.Add(this);
        try
        {
            Opened?.Invoke(this, EventArgs.Empty);
            return await _result.Task;
        }
        finally
        {
            root.Children.Remove(this);
            foreach (var child in previous) child.IsEnabled = true;
        }
    }
}
#else
internal sealed class AppDialog : Window
{
    public AppDialog()
    {
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MainWindow.ClearInputOnBackground(this);
    }

    public Task ShowDialog(MainWindow host, Window? owner = null)
    {
        if (double.IsNaN(Height)) SizeToContent = SizeToContent.Height;
        return ShowDialog(owner ?? (Window)TopLevel.GetTopLevel(host)!);
    }

    public Task<T> ShowDialog<T>(MainWindow host) => ShowDialog<T>((Window)TopLevel.GetTopLevel(host)!);
}
#endif

public partial class MainWindow
{
    private static void CloseDialog(Control panel)
    {
#if MOBILE
        panel.FindAncestorOfType<AppDialog>()?.Close();
#else
        (TopLevel.GetTopLevel(panel) as Window)?.Close();
#endif
    }
}
