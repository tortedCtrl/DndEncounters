using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Control HomebrewCard(Control summary, StackPanel details, bool expanded, string entity,
        Action edit, Action remove, Action refresh)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var confirmation = new WrapPanel { IsVisible = false, ItemSpacing = 10 };
        actions.Children.Add(ActionButton($"Редактировать {entity}", edit));
        actions.Children.Add(ActionButton($"Удалить {entity}", () => Confirm(true)));
        confirmation.Children.Add(new TextBlock { Text = $"Удалить {entity} из коллекции?", VerticalAlignment = VerticalAlignment.Center });
        confirmation.Children.Add(ActionButton("Отмена", () => Confirm(false)));
        var delete = ActionButton("Удалить", () =>
        {
            try { remove(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShowToast(new TextBlock { Text = $"Не удалось удалить {entity}. {ex.Message}", TextWrapping = TextWrapping.Wrap });
                return;
            }
            refresh();
        });
        delete.Content = "Удалить";
        confirmation.Children.Add(delete);
        details.Children.Add(actions);
        details.Children.Add(confirmation);
        return new Expander
        {
            Header = summary, Content = details, IsExpanded = expanded, Classes = { "dynamic-card" },
            BorderThickness = new Thickness(1), Padding = new Thickness(14),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };

        void Confirm(bool show)
        {
            actions.IsVisible = !show;
            confirmation.IsVisible = show;
        }
    }
}
