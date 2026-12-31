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
    private TextBlock? _sideStatus;
    private TextBlock? _sideStatus2;
    private string? _sideOpen;
    private readonly StackPanel _sideHeroPanel = new() { Margin = new Thickness(20, 8, 20, 28), Spacing = 16 };
    private readonly StackPanel _teams = new() { Margin = new Thickness(18), Spacing = 8 };
    private readonly StackPanel _sideMonsterPanel = new() { Margin = new Thickness(20, 8, 20, 28), Spacing = 16 };

    // Плавно открывает боковую панель боя ("heroes" / "monsters") или закрывает её (null).
    private void SetSidePanel(string? mode)
    {
        if (mode is not null && mode != _sideOpen)
        {
            SidePanelTitle.Text = mode == "heroes" ? "Герои" : mode == "teams" ? "Команды" : "Монстры";
            SidePanelScroll.Content = mode == "heroes" ? _sideHeroPanel : mode == "teams" ? _teams : _sideMonsterPanel;
            SidePanelScroll.Offset = default;
        }
        _sideOpen = mode;
        SideDrawer.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse(
            mode is null ? "translateX(-640px)" : "translateX(0px)");
        SidePanelDim.Opacity = mode is null ? 0 : 1;
        SidePanelDim.IsHitTestVisible = mode is not null;
    }
}
