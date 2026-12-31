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
    /// <summary>Карточка участника боя: изображение, хиты, инициатива, урон, лечение, концентрация.</summary>
    private Border BuildParticipantCard(Encounter encounter, EncounterMember member, bool isCurrent)
    {
        var card = new StackPanel { Spacing = 10 };

        var team = TeamButton(encounter,member);
        team.HorizontalAlignment = HorizontalAlignment.Right;

        StackPanel? details = null;
        if (isCurrent) card.Children.Add(TargetPicker(encounter,member));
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

        var header = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = 12, LineSpacing = 4,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        header.Children.Add(new TextBlock
        {
            Text = $"{(isCurrent ? "▶ " : "")}{member.Name} · инициатива {member.Initiative}" +
                   (member.MonsterId is null ? "" : $" · опасность {member.ChallengeRating} ({FormatXp(MonsterRules.ExperienceFor(member.ChallengeRating))} опыта)"),
            FontWeight = FontWeight.Bold,
            FontSize = 16, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });

        if (isCurrent)
            header.Children.Add(NextTurnButton(encounter));

        card.Children.Insert(0,FieldRow("*,Auto",header,team));
        var monster = member.Snapshot?.Monster;
        if (monster is not null)
        {
            var infoPanel = new StackPanel { Spacing = 8, IsVisible = false, Margin = new Thickness(8, 4, 8, 4) };
            infoPanel.Children.Add(MonsterDetailsView(monster));
            if (monster.ImagePaths.Count > 0)
                infoPanel.Children.Add(BuildImageGrid(monster.ImagePaths));
            details = infoPanel;
            infoPanel.IsVisible = _expanded.Contains(member.Id);
            if (monster.Spellcasting is {} casting)
            {
                var slots = new WrapPanel();
                foreach (var (level,max) in casting.Slots.OrderBy(x => x.Key))
                {
                    var used = member.UsedSlots.GetValueOrDefault(level);
                    void Change(int n) { member.UsedSlots[level] = Math.Clamp(n,0,max); SaveCombat(encounter); ShowCombat(encounter); }
                    slots.Children.Add(ActionButton($"{level} круг · {max-used}/{max} −", () => Change(used+1)));
                    slots.Children.Add(ActionButton("+", () => Change(used-1)));
                }
                if (casting.Slots.Count == 0) slots.Children.Add(new TextBlock { Text = "Ячейки не заданы" });
                card.Children.Add(slots);
            }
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
        card.Children.Add(ConditionButtons(encounter,member));
        var controls = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        if (monster is not null)
        {
            var (minHp, maxHp) = CombatHealth.HitPointRange(monster);
            var setHpInput = Input($"Хиты: {minHp}–{maxHp} или 2к6+2", "");
            controls.Children.Add(setHpInput);
            controls.Children.Add(ActionButton("Задать хиты", () =>
            {
                if (DescriptionRoll.CombatAmount(setHpInput.Text) is not {} result || result.Value < minHp || result.Value > maxHp)
                { ShowStatus($"Введите число хитов от {minHp} до {maxHp}.", isError: true); return; }
                CombatHealth.SetHitPoints(member, result.Value);
                if (result.Report.Length > 0) BattleNotice(result.Report);
                SaveCombat(encounter);
                ShowCombat(encounter);
            }));
        }
        var initiativeInput = Input("Инициатива или 1к20+2");
        controls.Children.Add(initiativeInput);
        controls.Children.Add(ActionButton("Задать инициативу", () =>
        {
            if (DescriptionRoll.CombatAmount(initiativeInput.Text,signed:true) is not {} initiative)
            {
                BattleNotice("Введите целое число или бросок, например 1к20+2.");
                return;
            }
            SetInitiative(encounter.ActiveCombat, member, initiative.Value);
            if (initiative.Report.Length > 0) BattleNotice(initiative.Report);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        var amount = Input("Число или 2к6+2");
        amount.MinWidth = 154;
        controls.Children.Add(amount);
        var damageType = Select(DamageTypes.All.Select(entry => entry.Name).Prepend("Тип урона"), "Тип урона");
        damageType.SelectedIndex = 0;
        controls.Children.Add(damageType);
        void ChangeHealth(bool damage)
        {
            if (DescriptionRoll.CombatAmount(amount.Text) is not {} roll)
            {
                BattleNotice("Введите неотрицательное число или бросок, например 2к6+2.");
                return;
            }
            DamageType? type = damageType.SelectedIndex > 0 ? DamageTypes.All[damageType.SelectedIndex-1].Type : null;
            long before = (long)(member.HitPoints ?? 0) + member.TempHitPoints;
            ApplyHealth(member,roll.Value,damage,type);
            SaveCombat(encounter);
            ShowCombat(encounter);
            if (roll.Report.Length > 0)
                BattleNotice($"{member.Name} · {roll.Report}\n{(damage ? "Урон" : "Лечение")} · {Math.Abs((long)(member.HitPoints ?? 0)+member.TempHitPoints-before)}");
        }
        controls.Children.Add(ActionButton("Лечить", () => ChangeHealth(false)));
        controls.Children.Add(ActionButton("Нанести урон", () => ChangeHealth(true)));
        controls.Children.Add(ActionButton(member.Concentrating ? "Концентрация: да" : "Концентрация",
            () =>
            {
                member.Concentrating = !member.Concentrating;
                SyncToSheet(member);
                SaveCombat(encounter);
                ShowCombat(encounter);
            }, primary: member.Concentrating));
        controls.Children.Add(ActionButton("Удалить", () =>
        {
            RemoveCombatant(encounter.ActiveCombat, member);
            if (isCurrent) BeginCombatTurn(encounter.ActiveCombat);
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
            if (DescriptionRoll.CombatAmount(tempHpInput.Text) is not {} tempValue)
            {
                ShowStatus("Введите неотрицательное целое число временных хитов.", isError: true);
                return;
            }
            member.TempHitPoints = tempValue.Value;
            SyncToSheet(member);
            if (tempValue.Report.Length > 0) BattleNotice(tempValue.Report);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        card.Children.Add(tempRow);

        var result = CardWithContent(card);
        result.Tag = member;
        result.Tapped += (_,e) =>
        {
            if (e.Source is Visual v && v.GetSelfAndVisualAncestors().Any(x => x is Button or TextBox or ComboBox or CheckBox)) return;
            if (details != null)
            {
                if (!_expanded.Add(member.Id)) _expanded.Remove(member.Id);
                details.IsVisible = !details.IsVisible;
            }
            else if (member.BattleHero?.Sheet != null) OpenBattleSheet(encounter,member);
        };
        return result;
    }
}
