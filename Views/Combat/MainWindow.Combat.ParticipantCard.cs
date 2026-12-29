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
    /// <summary>Карточка участника боя: изображение, хиты, инициатива, урон, лечение, концентрация.</summary>
    private Border BuildParticipantCard(Encounter encounter, EncounterMember member, bool isCurrent)
    {
        var card = new StackPanel { Spacing = 10 };

        var memberImagePath = member.ImagePath;
        if (!string.IsNullOrWhiteSpace(memberImagePath))
        {
            var memberBitmap = TryLoadBitmap(memberImagePath);
            if (memberBitmap is not null)
                card.Children.Add(new Avalonia.Controls.Image
                {
                    Source = memberBitmap,
                    Height = 180,
                    MaxWidth = 320,
                    Stretch = Avalonia.Media.Stretch.Uniform,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left
                });
            else
                card.Children.Add(new TextBlock { Text = "Изображение утеряно", Foreground = Brush.Parse("#D97777"), FontStyle = FontStyle.Italic });
        }

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        header.Children.Add(new TextBlock
        {
            Text = $"{(isCurrent ? "▶ " : "")}{member.Name} · инициатива {member.Initiative}" +
                   (member.MonsterId is null ? "" : $" · опасность {member.ChallengeRating} ({FormatXp(MonsterRules.ExperienceFor(member.ChallengeRating))} опыта)"),
            FontWeight = FontWeight.Bold,
            FontSize = 16,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });

        if (isCurrent)
            header.Children.Add(NextTurnButton(encounter));

        card.Children.Add(header);
        var monster = member.Snapshot?.Monster;
        if (monster is not null)
        {
            var infoPanel = new StackPanel { Spacing = 8, IsVisible = false, Margin = new Thickness(8, 4, 8, 4) };
            infoPanel.Children.Add(MonsterDetailsView(monster));
            if (monster.ImagePaths.Count > 0)
                infoPanel.Children.Add(BuildImageGrid(monster.ImagePaths));
            var infoButton = ActionButton("ⓘ Информация о монстре", () => infoPanel.IsVisible = !infoPanel.IsVisible);
            card.Children.Add(infoButton);
            card.Children.Add(infoPanel);
        }
        if (member.MonsterId is not null)
        {
            card.Children.Add(ActionButton("🎲 Бросить хиты", () =>
            {
                if (monster is null) return;
                CombatHealth.RollHitPoints(member, monster);
                SaveCombat(encounter);
                ShowCombat(encounter);
            }));
        }

        CombatHealth.NormalizeHitPoints(member);

        var hpRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 4, 0, 4) };
        hpRow.Children.Add(new TextBlock
        {
            Text = $"♥  {member.HitPoints} / {member.MaxHitPoints} хитов",
            FontSize = 24,
            FontWeight = FontWeight.Bold
        });
        if (member.TempHitPoints > 0)
            hpRow.Children.Add(new TextBlock
            {
                Text = $"+{member.TempHitPoints} временных",
                FontSize = 20,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = ThemeBrush("TempHpBrush")
            });
        card.Children.Add(hpRow);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (monster is not null)
        {
            var (minHp, maxHp) = CombatHealth.HitPointRange(monster);
            var setHpInput = Input($"Хиты: {minHp}–{maxHp}", "");
            controls.Children.Add(setHpInput);
            controls.Children.Add(ActionButton("Задать хиты", () =>
            {
                if (ParseInt(setHpInput.Text) is not int hp || hp < minHp || hp > maxHp)
                { ShowStatus($"Введите число хитов от {minHp} до {maxHp}.", isError: true); return; }
                CombatHealth.SetHitPoints(member, hp);
                SaveCombat(encounter);
                ShowCombat(encounter);
            }));
        }
        var initiativeInput = Input("Инициатива");
        controls.Children.Add(initiativeInput);
        controls.Children.Add(ActionButton("Задать инициативу", () =>
        {
            if (ParseInt(initiativeInput.Text) is not int initiative)
            {
                ShowStatus("Введите целое число инициативы.", isError: true);
                return;
            }
            SetInitiative(encounter.ActiveCombat, member, initiative);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        var amount = Input("Количество");
        controls.Children.Add(amount);
        // Тип урона выбирается только для монстров: у них есть иммунитеты, сопротивления и уязвимости.
        ComboBox? damageType = null;
        if (member.MonsterId is not null)
        {
            damageType = Select(DamageTypes.All.Select(entry => entry.Name).Prepend("Тип урона"), "Тип урона");
            damageType.SelectedIndex = 0;
            controls.Children.Add(damageType);
        }
        controls.Children.Add(ActionButton("Лечить", () =>
        {
            if (ParseInt(amount.Text) is not int value || value < 0)
            {
                ShowStatus("Введите неотрицательное целое число хитов.", isError: true);
                return;
            }
            CombatHealth.Heal(member, value);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        controls.Children.Add(ActionButton("Нанести урон", () =>
        {
            if (ParseInt(amount.Text) is not int value || value < 0)
            {
                ShowStatus("Введите неотрицательное целое число хитов.", isError: true);
                return;
            }
            DamageType? selectedType = damageType is { SelectedIndex: > 0 }
                ? DamageTypes.All[damageType.SelectedIndex - 1].Type : null;
            if (CombatHealth.ApplyDamage(member, value, monster, selectedType) is { } check)
                ShowConcentrationToast(member, check);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        controls.Children.Add(ActionButton(member.Concentrating ? "Концентрация: да" : "Концентрация",
            () =>
            {
                member.Concentrating = !member.Concentrating;
                SaveCombat(encounter);
                ShowCombat(encounter);
            }, primary: member.Concentrating));
        controls.Children.Add(ActionButton("Удалить", () =>
        {
            RemoveCombatant(encounter.ActiveCombat, member);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        card.Children.Add(controls);

        // Временные хиты: отдельное поле, значение заменяет прежнее (0 — убрать).
        var tempRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var tempHpInput = Input("Временные хиты");
        tempRow.Children.Add(tempHpInput);
        tempRow.Children.Add(ActionButton("Задать временные хиты", () =>
        {
            if (ParseInt(tempHpInput.Text) is not int tempValue || tempValue < 0)
            {
                ShowStatus("Введите неотрицательное целое число временных хитов.", isError: true);
                return;
            }
            member.TempHitPoints = tempValue;
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        card.Children.Add(tempRow);

        return CardWithContent(card);
    }
}
