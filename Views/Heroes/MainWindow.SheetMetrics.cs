using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void Metrics(int[] dc)
        {
            Control Frame(string label,string value,bool shield = false,Button? button = null)
            {
                string outline = shield ? "M 12 1 H 88 Q 89 10 99 11 V 40 Q 99 72 50 89 Q 1 72 1 40 V 11 Q 11 10 12 1 Z"
                    : "M 12 1 H 88 L 99 12 V 78 L 88 89 H 12 L 1 78 V 12 Z";
                var geometry = Geometry.Parse(outline);
                var number = Text(value,25,true);
                var title = Text(label.ToUpperInvariant(),11);
                title.TextAlignment = number.TextAlignment = TextAlignment.Center;
                var inside = editor == null ? Stack(number,title) :
                    Stack(editor.Value(label == "СЛ магии" ? "СЛ заклинаний" : label,value),title);
                inside.VerticalAlignment = VerticalAlignment.Center;
                if (shield) inside.Margin = new Thickness(0,0,0,8);
                var face = new Grid { Height = 91, Children =
                {
                    new Path { Data = geometry, Stroke = Gold, StrokeThickness = 2, Fill = Paper, Stretch = Stretch.Fill },
                    new Path { Data = geometry, Stroke = Gold, StrokeThickness = .7, Stretch = Stretch.Fill, Margin = new Thickness(4) },
                    inside
                }};
                if (button == null || editor != null) return face;
                button.BorderThickness = new Thickness(0);
                button.Padding = new Thickness(0);
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Content = face;
                button.Background = Brushes.Transparent;
                return button;
            }
            Control Ribbon(string label,string value,bool round)
            {
                var seal = new Border { CornerRadius = new CornerRadius(round ? 22 : 6), Width = 41, Height = 41,
                    BorderBrush = Red, BorderThickness = new Thickness(1.5), Background = Paper,
                    Child = Text(value,18,true) };
                seal.Child.HorizontalAlignment = HorizontalAlignment.Center;
                seal.Child.VerticalAlignment = VerticalAlignment.Center;
                var title = Text(label.ToUpperInvariant(),12,true);
                title.VerticalAlignment = VerticalAlignment.Center;
                return new Border { BorderBrush = Gold, BorderThickness = new Thickness(1),CornerRadius = new CornerRadius(8,16,16,8),
                    Background = Paper,Child = FieldRow("45,*",seal,title) };
            }
            var inspire = Button("",() => Commit(() => S.Inspired = !S.Inspired));
            inspire.HorizontalAlignment = inspire.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            inspire.BorderThickness = inspire.Padding = new Thickness(0);
            inspire.Content = Ribbon("Вдохновение",S.Inspired ? "★" : "☆",false);
            ToolTip.SetTip(inspire,"Вдохновение");
            body.Children.Add(FieldRow("1.6*,*,1.18*,*,*",Stack(inspire,editor == null ? Ribbon("Мастерство",FormatModifier(stats.Mastery),true) : w.Field("Мастерство",editor.Value("Мастерство",FormatModifier(stats.Mastery)))),
                Frame("КД",stats.Armor.ToString(),true),Frame("Инициатива",FormatModifier(stats.InitiativeBonus),
                    button:Roll("Инициатива",stats.InitiativeBonus,initiative:true)),Frame("Скорость",$"{stats.WalkingSpeed}"),
                Frame("СЛ магии",dc.Length > 0 ? string.Join("/",dc) : S.Get("СЛ заклинаний") is {Length:>0} n ? n : "—")));
        }

        private Control Senses()
        {
            Control Value(string name,string icon)
            {
                int value = name == "Восприятие" ? stats.Passive : 10 + stats.SkillBonus(name);
                var item = new Border { Background = w.ThemeBrush("SheetBase"),CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(5,3), Child = Text($"{icon} {value}",15,true) };
                ToolTip.SetTip(item,$"{MonsterRules.SkillAbilities[name]} ({name})");
                return item;
            }
            var senses = new WrapPanel { ItemSpacing = 6,LineSpacing = 4,Children =
                {Value("Восприятие","◉"),Value("Проницательность","◎"),Value("Анализ","⚲")} };
            return Box("Пассивные чувства",senses);
        }
    }
}
