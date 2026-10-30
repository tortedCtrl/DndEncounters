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
    // Всплывающая подсказка в правом нижнем углу: линия сокращается около 5 секунд,
    // при наведении курсора отсчёт останавливается, после окончания подсказка плавно исчезает.
    private void ShowToast(Control content)
    {
        const double totalMilliseconds = 5000;
        var remaining = totalMilliseconds;
        var hovered = false;
        var fading = false;

        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = 1,
            Value = 1,
            Height = 4,
            MinHeight = 4,
            ShowProgressText = false,
            Foreground = Brush.Parse("#C69A53"),
            Background = Brushes.Transparent
        };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(content);
        body.Children.Add(progress);

        var toast = new Border
        {
            Width = 340,
            Padding = new Thickness(14, 12, 14, 10),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Opacity = 1,
            Child = body,
            Transitions = new Transitions
            {
                new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(400) }
            }
        };
        toast.Classes.Add("dynamic-card");
        toast.PointerEntered += (_, _) => hovered = true;
        toast.PointerExited += (_, _) => hovered = false;

        while (ToastPanel.Children.Count >= 4)
            ToastPanel.Children.RemoveAt(0);
        ToastPanel.Children.Add(toast);

        var last = DateTime.UtcNow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        timer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            var elapsed = (now - last).TotalMilliseconds;
            last = now;
            if (fading)
                return;
            if (!hovered)
                remaining -= elapsed;
            progress.Value = Math.Max(0, remaining / totalMilliseconds);
            if (remaining > 0)
                return;
            fading = true;
            toast.Opacity = 0;
            DispatcherTimer.RunOnce(() =>
            {
                ToastPanel.Children.Remove(toast);
                timer.Stop();
            }, TimeSpan.FromMilliseconds(450));
        };
        timer.Start();
    }

    private void ShowConcentrationToast(EncounterMember member, int damage, int hitPointsLeft)
    {
        var dc = Math.Max(10, damage / 2);
        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(new TextBlock
        {
            Text = $"✦ Концентрация: {member.Name}",
            FontWeight = FontWeight.Bold,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = $"Получено урона: {damage}. Спасбросок Телосложения, СЛ {dc}.",
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = "СЛ равна 10 или половине полученного урона (с округлением вниз), в зависимости от того, что больше.",
            FontSize = 12,
            Foreground = MutedBrushValue,
            TextWrapping = TextWrapping.Wrap
        });

        var monster = member.MonsterId is Guid monsterId ? _monsters.FirstOrDefault(item => item.Id == monsterId) : null;
        if (monster is not null)
        {
            var constitution = MonsterRules.AbilityModifier(monster.Abilities.GetValueOrDefault("Телосложение", 10));
            var proficient = monster.SavingThrows.Contains("Телосложение");
            var bonus = constitution + (proficient ? monster.ProficiencyBonus : 0);
            var roll = Random.Shared.Next(1, 21);
            var total = roll + bonus;
            var success = total >= dc;
            content.Children.Add(new TextBlock
            {
                Text = $"Бросок монстра: {total} (d20: {roll} {FormatModifier(bonus)})",
                FontWeight = FontWeight.SemiBold
            });
            content.Children.Add(new TextBlock
            {
                Text = success ? "Успех!" : "Провал!",
                FontSize = 16,
                FontWeight = FontWeight.Bold,
                Foreground = Brush.Parse(success ? "#4FAE7B" : "#D24B4B")
            });
        }

        if (hitPointsLeft <= 0)
            content.Children.Add(new TextBlock
            {
                Text = "Хиты на нуле: концентрация прерывается в любом случае.",
                FontSize = 12,
                Foreground = MutedBrushValue,
                TextWrapping = TextWrapping.Wrap
            });

        ShowToast(content);
    }
}
