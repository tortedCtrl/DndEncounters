using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DndEncounters;

public partial class MainWindow
{
    private TabControl ArticleTabs(StackPanel list, string title,
        out Action<object, string, Func<Action, StackPanel>> open)
    {
        var tabs = new TabControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        var index = new TabItem { Header = title, Content = list.Tag };
        tabs.ItemsPanel = new Avalonia.Controls.Templates.FuncTemplate<Panel?>(() => new WrapPanel());
        const int maxArticles = 15;
        tabs.Items.Add(index);
        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == tabs && tabs.SelectedItem is TabItem { Content: ScrollViewer scroll })
            {
                _pageScroll = scroll;
                _pageScrollOffset = scroll.Offset;
            }
        };
        open = (item, name, build) =>
        {
            var detail = tabs.Items.OfType<TabItem>().FirstOrDefault(t => ReferenceEquals(t.Tag, item));
            if (detail == null)
            {
                if (tabs.Items.Count - 1 >= maxArticles)
                {
                    ShowToast(new TextBlock { Text = $"Открыто {maxArticles} статей. Закройте одну из вкладок.", TextWrapping = TextWrapping.Wrap });
                    return;
                }
                var close = new Button { Content = "×", Classes = { "quiet" }, Padding = new Thickness(6, 0), MinWidth = 28 };
                ToolTip.SetTip(close, $"Закрыть «{name}»");
                Avalonia.Automation.AutomationProperties.SetName(close, $"Закрыть «{name}»");
                var status = _status;
                var refresh = _refreshSheet;
                detail = new TabItem
                {
                    Header = FieldRow("*,Auto", new TextBlock { Text = name, MaxWidth = 180, TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center }, close),
                    Content = build(() => tabs.SelectedItem = index).Tag,
                    Tag = item
                };
                _status = status;
                _refreshSheet = refresh;
                close.Click += (_, e) =>
                {
                    e.Handled = true;
                    if (tabs.SelectedItem == detail) tabs.SelectedIndex = tabs.Items.IndexOf(detail) - 1;
                    tabs.Items.Remove(detail);
                };
                tabs.Items.Add(detail);
            }
            tabs.SelectedItem = detail;
        };
        return tabs;
    }

    private sealed class ArticleSection : StackPanel
    {
        internal StackPanel Body { get; } = new() { Spacing = 9 };
        private readonly TextBlock arrow = new() { Width = 18, VerticalAlignment = VerticalAlignment.Center };

        internal ArticleSection(TextBlock title, int level, Button? back)
        {
            Spacing = 7;
            Margin = new Thickness(0, 6, 0, 0);
            title.FontSize = level switch { 1 => 22, 2 => 19, 3 => 17, _ => 15 };
            title.FontWeight = FontWeight.SemiBold;
            var toggle = new Button
            {
                Content = FieldRow("Auto,*", arrow, title), Classes = { "quiet" },
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 4)
            };
            Avalonia.Automation.AutomationProperties.SetName(toggle, title.Text ?? "Раздел");
            toggle.Click += (_, _) => Expand(!Body.IsVisible);
            Children.Add(back == null ? toggle : FieldRow("*,Auto", toggle, back));
            Children.Add(Body);
            Expand(true);
        }

        internal void Expand(bool expanded)
        {
            Body.IsVisible = expanded;
            arrow.Text = expanded ? "▾" : "▸";
        }
    }

    private static void JumpToArticle(ScrollViewer scroll, Control target)
    {
        foreach (var section in target.GetVisualAncestors().OfType<ArticleSection>()) section.Expand(true);
        if (target is ArticleSection current) current.Expand(true);
        scroll.UpdateLayout();
        if (target.TranslatePoint(default, scroll) is { } point)
            scroll.Offset = new Vector(0, scroll.Offset.Y + point.Y - 12);
    }

    private void RenderArticle(StackPanel panel, IEnumerable<ArticleBlock> blocks, string key,
        Action<ArticleBlock, Control>? register = null, Func<ArticleBlock, Button?>? back = null)
    {
        Control Paragraph(string text)
        {
            var value = ArticleMarkdown.Format(key, text);
            if (value.StartsWith("> "))
                return new Border
                {
                    BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = ThemeBrush("SummaryBrush"),
                    Background = ThemeBrush("RaisedBrush"), Padding = new Thickness(14, 8),
                    Child = ClassParagraph(value[2..], true)
                };
            var paragraph = ClassParagraph(value, true);
            paragraph.LineHeight = 22;
            if (value.StartsWith("- ") || value.StartsWith("• ")) paragraph.Margin = new Thickness(16, 0, 0, 0);
            return paragraph;
        }

        var path = new Stack<(int Level, StackPanel Panel)>();
        path.Push((0, panel));
        foreach (var block in blocks)
        {
            Control content;
            if (block.Heading > 0)
            {
                while (path.Peek().Level >= block.Heading) path.Pop();
                var section = new ArticleSection(ClassParagraph(block.Text), block.Heading, back?.Invoke(block));
                path.Peek().Panel.Children.Add(section);
                path.Push((block.Heading, section.Body));
                content = section;
            }
            else
            {
                content = block.Rows is { } rows
                    ? DisplayTable(rows.ToList(), renderCell: (r, c) => r == 0 && !rows[r][c].Contains('⟦') ? null : Paragraph(rows[r][c]))
                    : Paragraph(block.Text);
                if (back?.Invoke(block) is { } button) content = FieldRow("*,Auto", content, button);
                path.Peek().Panel.Children.Add(content);
            }
            register?.Invoke(block, content);
        }
    }
}
