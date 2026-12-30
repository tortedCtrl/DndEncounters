using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private Control MonsterDetailsView(Monster monster)
    {
        if (DescribeSpells(monster) is not { } casting)
            return CreateFormattedTextBlock(MonsterDetails(monster));

        var (before, after) = MonsterDetailParts(monster);
        var panel = new StackPanel { Spacing = 6 };
        var features = CreateFormattedTextBlock(before);
        if (!string.IsNullOrWhiteSpace(monster.Traits))
            features.Margin = new Thickness(0, 0, 0, 21 - panel.Spacing);
        panel.Children.Add(features);
        panel.Children.Add(SpellcastingView(casting));
        if (after.Length > 0)
        {
            var actions = CreateFormattedTextBlock(after);
            actions.Margin = new Thickness(0, 12, 0, 0);
            panel.Children.Add(actions);
        }
        return panel;
    }

    private Control SpellcastingView(SpellDescription casting)
    {
        var panel = new StackPanel { Spacing = 6 };
        var intro = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
        intro.Inlines!.Add(new Run
        {
            Text = SpellDescription.Title, FontWeight = FontWeight.Bold, FontStyle = FontStyle.Italic
        });
        intro.Inlines.Add(new Run { Text = " " + casting.Introduction });
        panel.Children.Add(intro);

        foreach (var row in casting.Rows)
        {
            var items = new WrapPanel { ItemSpacing = 5, LineSpacing = 2 };
            items.Children.Add(new TextBlock
            {
                Text = row.Label + (row.Spells.Length == 0 ? row.Ending : ""),
                FontWeight = FontWeight.Bold, LineHeight = 21, TextWrapping = TextWrapping.Wrap
            });
            for (var i = 0; i < row.Spells.Length; i++)
            {
                var spell = row.Spells[i];
                items.Children.Add(SpellLink(spell, i == row.Spells.Length - 1 ? row.Ending : ","));
            }
            var bullet = new TextBlock { Text = "•", Foreground = ThemeBrush("SummaryBrush"), LineHeight = 21 };
            Grid.SetColumn(items, 1);
            panel.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("16,*"), Children = { bullet, items } });
        }
        return panel;
    }
}
