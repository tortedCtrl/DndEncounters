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
    // Подписи и число сегментов определяются действующими правилами.
    private Control CreateDifficultyMeter(out Action<List<EncounterMember>, List<EncounterMember>> update)
    {
        var bands = GameRules.DifficultyBands;
        var columns = string.Join(",", Enumerable.Repeat("*", bands.Length));
        string[] colors = ["#4FAE7B", "#D9B94A", "#E58A3A", "#D24B4B"];
        const string neutralColor = "#7A808C";
        var muted = MutedBrushValue;
        var strong = ThemeBrush("TextBrush");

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
            Background = ThemeBrush("TrackBrush")
        };
        var dividers = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), IsHitTestVisible = false };
        for (var index = 0; index < bands.Length - 1; index++)
        {
            var divider = new Border
            {
                Width = 2,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = ThemeBrush("CardBrush")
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

        var labelRow = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), Margin = new Thickness(0, 4, 0, 0) };
        var labelBlocks = new TextBlock[bands.Length];
        for (var index = 0; index < bands.Length; index++)
        {
            labelBlocks[index] = new TextBlock
            {
                Text = bands[index].Name,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = muted
            };
            Grid.SetColumn(labelBlocks[index], index);
            labelRow.Children.Add(labelBlocks[index]);
        }

        var section = Section("Сложность и опыт", GameRules.DifficultyDescription);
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
            var thresholds = result.Thresholds.Select((xp, index) =>
                $"{bands[index].Name.ToLowerInvariant()} {FormatXp(xp)}");
            details.Text = $"Скорректированный опыт {FormatXp(result.AdjustedXp)} = {FormatXp(result.BaseXp)} × {result.Multiplier:0.##}. " +
                $"Пороги для {result.PartySize} героев: {string.Join(", ", thresholds)}.";
            fraction = result.Fill;
            var color = result.Level == 0 ? neutralColor : colors[Math.Min(result.Level, colors.Length) - 1];
            fill.Background = new SolidColorBrush(Color.Parse(color));
            for (var index = 0; index < labelBlocks.Length; index++)
            {
                var active = index == result.Level - 1;
                labelBlocks[index].FontWeight = active ? FontWeight.Bold : FontWeight.Normal;
                labelBlocks[index].Foreground = active ? strong : muted;
            }
            ApplyFill();
        };
        return section;
    }

    private int? HeroLevel(EncounterMember member) => member.Snapshot is { } snapshot
        ? snapshot.HeroLevel
        : _heroes.FirstOrDefault(hero => hero.Id == member.HeroId)?.Level;

    private List<int> PartyLevels(IEnumerable<EncounterMember> heroes) =>
        heroes.SelectMany(member => Enumerable.Repeat(
                HeroLevel(member) ?? 1,
                Math.Max(1, member.Count)))
            .ToList();
}
