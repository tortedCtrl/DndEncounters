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
            var star = Button(S.Inspired ? "★" : "☆", () => Commit(() => S.Inspired = !S.Inspired));
            var help = Button("Вдохновение", () => Notice("Звезда выдаёт или снимает вдохновение. Потратьте его до атаки, проверки или спасброска, чтобы бросить с преимуществом."));
            var mastery = editor == null ? (Control)Text($"БМ {FormatModifier(stats.Mastery)}",16,true)
                : w.Field("БМ", editor.Value("Мастерство",FormatModifier(stats.Mastery)));
            body.Children.Add(HeroRow(star, help, mastery));
            var metrics = new FormGrid(2) { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
            void Add(string label, string value, string formula)
            {
                var frame = Frame(label, value, label == "КД", Button("", () => Notice(formula)));
                Grid.SetColumn(frame, metrics.Children.Count);
                metrics.Children.Add(frame);
            }
            Add("КД", stats.Armor.ToString(), $"КД = основа {stats.BaseArmor} и поправки {FormatModifier(stats.Armor - stats.BaseArmor)} = {stats.Armor}.");
            Add("Инициатива", FormatModifier(stats.InitiativeBonus), $"Ловкость {FormatModifier(stats.Mod("Ловкость"))} и поправки {FormatModifier(stats.InitiativeBonus - stats.Mod("Ловкость"))}. Бросок к20 {FormatModifier(stats.InitiativeBonus)}.");
            Add("Скорость", stats.WalkingSpeed.ToString(), $"Скорость = {stats.BaseSpeed} {FormatModifier(stats.WalkingSpeed - stats.BaseSpeed)} = {stats.WalkingSpeed} футов. Клетка 5 футов · {stats.WalkingSpeed / 5.0:0.##} кл.");
            Add("СЛ магии", dc.Length > 0 ? string.Join("/",dc) : S.Get("СЛ заклинаний") is {Length:>0} n ? n : "—",
                dc.Length == 0 ? "СЛ = 8 + БМ + модификатор характеристики заклинателя + поправки." :
                string.Join("\n", S.Classes.Where(c => SpellRules2014.CanCast(c) && c.Casting.Length > 0).Select(c =>
                {
                    int basis = 8 + stats.Mastery + stats.Mod(c.Casting);
                    int total = stats.Value(SelfParameter.SpellSaveDc, basis);
                    return $"{c.Name} · 8 + БМ {stats.Mastery} {FormatModifier(stats.Mod(c.Casting))} ({c.Casting}) {FormatModifier(total-basis)} = {total}";
                })));
            body.Children.Add(metrics);
            if (editor == null) body.Children.Add(Roll("Бросок инициативы",stats.InitiativeBonus,initiative:true));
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
