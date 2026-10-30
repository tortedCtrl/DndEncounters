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

public partial class MainWindow : Window
{
    // Шкала сложности: четыре сегмента, плавное заполнение и перекраска при изменении уровня.
    private Control CreateDifficultyMeter(out Action<List<EncounterMember>, List<EncounterMember>> update)
    {
        string[] names = ["Легко", "Средне", "Сложно", "Смертельно"];
        string[] colors = ["#4FAE7B", "#D9B94A", "#E58A3A", "#D24B4B"];
        const string neutralColor = "#7A808C";
        var muted = MutedBrushValue;
        var strong = Brush.Parse(_isLightTheme ? "#20232A" : "#E9E7E2");

        var summary = new TextBlock { FontSize = 16, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var experience = new TextBlock { FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var details = new TextBlock { FontSize = 12, Foreground = muted, TextWrapping = TextWrapping.Wrap };

        var fill = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0,
            Background = new SolidColorBrush(Color.Parse(neutralColor)),
            Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = Layoutable.WidthProperty,
                    Duration = TimeSpan.FromMilliseconds(700),
                    Easing = new CubicEaseOut()
                },
                new BrushTransition
                {
                    Property = Border.BackgroundProperty,
                    Duration = TimeSpan.FromMilliseconds(500)
                }
            }
        };
        var clip = new Border { Height = 14, CornerRadius = new CornerRadius(7), ClipToBounds = true, Child = fill };
        var back = new Border
        {
            Height = 14,
            CornerRadius = new CornerRadius(7),
            Background = Brush.Parse(_isLightTheme ? "#DEDCD5" : "#252B38")
        };
        var dividers = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), IsHitTestVisible = false };
        for (var index = 0; index < 3; index++)
        {
            var divider = new Border
            {
                Width = 2,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brush.Parse(_isLightTheme ? "#FFFFFF" : "#191E29")
            };
            Grid.SetColumn(divider, index);
            dividers.Children.Add(divider);
        }
        var track = new Grid();
        track.Children.Add(back);
        track.Children.Add(clip);
        track.Children.Add(dividers);

        var fraction = 0d;
        void ApplyFill() => fill.Width = Math.Max(0, track.Bounds.Width * fraction);
        track.SizeChanged += (_, _) => ApplyFill();

        var labelRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), Margin = new Thickness(0, 4, 0, 0) };
        var labelBlocks = new TextBlock[4];
        for (var index = 0; index < 4; index++)
        {
            labelBlocks[index] = new TextBlock
            {
                Text = names[index],
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = muted
            };
            Grid.SetColumn(labelBlocks[index], index);
            labelRow.Children.Add(labelBlocks[index]);
        }

        var section = Section("Сложность и опыт", "Расчёт по правилам DMG 2014: пороги опыта героев и множитель числа монстров.");
        var body = (StackPanel)section.Child!;
        body.Children.Add(summary);
        body.Children.Add(track);
        body.Children.Add(labelRow);
        body.Children.Add(experience);
        body.Children.Add(details);

        update = (heroes, monsters) =>
        {
            var result = MonsterRules.CalculateDifficulty(monsters, PartyLevels(heroes));
            var partySize = MonsterRules.PartySize(heroes);
            var totalXp = MonsterRules.MonsterExperience(monsters);

            experience.Text = monsters.Count == 0
                ? ""
                : partySize > 0
                    ? $"Опыт за энкаунтер: {FormatXp(totalXp)} · по {FormatXp(MonsterRules.ExperiencePerHero(totalXp, partySize))} на героя"
                    : $"Опыт за энкаунтер: {FormatXp(totalXp)}";

            if (result is null)
            {
                summary.Text = "Сложность: добавьте героев и монстров.";
                details.Text = "";
                fraction = 0;
                fill.Background = new SolidColorBrush(Color.Parse(neutralColor));
                foreach (var block in labelBlocks)
                {
                    block.FontWeight = FontWeight.Normal;
                    block.Foreground = muted;
                }
                ApplyFill();
                return;
            }

            summary.Text = $"Сложность: {result.Label}";
            details.Text = $"Скорректированный опыт {FormatXp(result.AdjustedXp)} = {FormatXp(result.BaseXp)} × {result.Multiplier:0.##}. " +
                $"Пороги для {result.PartySize} героев: легко {FormatXp(result.Easy)}, средне {FormatXp(result.Medium)}, " +
                $"сложно {FormatXp(result.Hard)}, смертельно {FormatXp(result.Deadly)}.";
            fraction = result.Fill;
            fill.Background = new SolidColorBrush(Color.Parse(result.Level == 0 ? neutralColor : colors[result.Level - 1]));
            for (var index = 0; index < 4; index++)
            {
                var active = index == result.Level - 1;
                labelBlocks[index].FontWeight = active ? FontWeight.Bold : FontWeight.Normal;
                labelBlocks[index].Foreground = active ? strong : muted;
            }
            ApplyFill();
        };
        return section;
    }

    private List<int> PartyLevels(IEnumerable<EncounterMember> heroes) =>
        heroes.SelectMany(member => Enumerable.Repeat(
                member.HeroId is Guid heroId ? _heroes.FirstOrDefault(hero => hero.Id == heroId)?.Level ?? 1 : 1,
                Math.Max(1, member.Count)))
            .ToList();
}
