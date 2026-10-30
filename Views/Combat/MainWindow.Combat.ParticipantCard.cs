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

        var memberImagePath = member.MonsterId is null ? ResolveHeroImagePath(member) : member.ImagePath;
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
        {
            header.Children.Add(ActionButton("Следующий ход", () =>
            {
                var count = Combatants(encounter).Count;

                if (count == 0)
                    return;

                if (encounter.CurrentTurn + 1 >= count)
                {
                    encounter.CurrentTurn = 0;
                    encounter.Round++;
                }
                else
                {
                    encounter.CurrentTurn++;
                }

                SaveCombat(encounter);
                ShowCombat(encounter, scrollToActive: true);
            }, primary: true));
        }

        card.Children.Add(header);
        if (member.MonsterId is Guid detailMonsterId)
        {
            var sourceMonster = _monsters.FirstOrDefault(m => m.Id == detailMonsterId);
            if (sourceMonster is not null)
            {
                var infoPanel = new StackPanel { Spacing = 8, IsVisible = false, Margin = new Thickness(8, 4, 8, 4) };
                infoPanel.Children.Add(CreateFormattedTextBlock(MonsterDetails(sourceMonster)));
                if (sourceMonster.ImagePaths.Count > 0)
                    infoPanel.Children.Add(BuildImageGrid(sourceMonster.ImagePaths));
                var infoButton = ActionButton("ⓘ Информация о монстре", () => infoPanel.IsVisible = !infoPanel.IsVisible);
                card.Children.Add(infoButton);
                card.Children.Add(infoPanel);
            }
        }
        if (member.MonsterId is not null)
        {

            card.Children.Add(ActionButton("🎲 Бросить хиты", () =>
            {
                var monster = _monsters.FirstOrDefault(m => m.Id == member.MonsterId);

                if (monster == null)
                    return;

                var count = Math.Max(0, monster.HitDiceCount ?? 0);
                var sides = ParseDieSides(monster.HitDie);
                var modifier = monster.HitPointModifier ?? 0;

                var rolled = Enumerable.Range(0, count)
                    .Sum(_ => Random.Shared.Next(1, sides + 1)) + modifier;

                var hp = Math.Max(1, rolled);

                member.HitPoints = hp;
                member.MaxHitPoints = hp;

                SaveCombat(encounter);
                ShowCombat(encounter);
            }));

        }

        var health = member.HitPoints ?? 0;

        var maxHealth = member.MaxHitPoints
            ?? (member.MonsterId is Guid monsterId
                ? _monsters.FirstOrDefault(m => m.Id == monsterId)?.EffectiveHitPoints
                : member.HeroId is Guid heroId
                    ? _heroes.FirstOrDefault(h => h.Id == heroId)?.HitPoints
                    : null)
            ?? health;

        maxHealth = Math.Max(0, maxHealth);
        health = Math.Clamp(health, 0, maxHealth);
        member.HitPoints = health;
        member.MaxHitPoints = maxHealth;

        var hpRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 4, 0, 4) };
        hpRow.Children.Add(new TextBlock
        {
            Text = $"♥  {health} / {maxHealth} хитов",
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
                Foreground = Brush.Parse(_isLightTheme ? "#1F6FA8" : "#5BB5E8")
            });
        card.Children.Add(hpRow);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (member.MonsterId is Guid hpMonsterId)
        {
            var hpMonster = _monsters.FirstOrDefault(m => m.Id == hpMonsterId);
            if (hpMonster is not null)
            {
                var sides = ParseDieSides(hpMonster.HitDie);
                var dice = Math.Max(0, hpMonster.HitDiceCount ?? 0);
                var modifier = hpMonster.HitPointModifier ?? 0;
                var minHp = Math.Max(1, dice + modifier);
                var maxHp = Math.Max(1, dice * sides + modifier);
                var setHpInput = Input($"Хиты: {minHp}–{maxHp}", "");
                controls.Children.Add(setHpInput);
                controls.Children.Add(ActionButton("Задать хиты", () =>
                {
                    if (ParseInt(setHpInput.Text) is not int hp || hp < minHp || hp > maxHp)
                    { ShowStatus($"Введите число хитов от {minHp} до {maxHp}.", isError: true); return; }
                    member.HitPoints = hp; member.MaxHitPoints = hp; SaveCombat(encounter); ShowCombat(encounter);
                }));
            }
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
            member.Initiative = initiative;
            SortTurns(encounter);
            SaveCombat(encounter);
            ShowCombat(encounter);
        }));
        var amount = Input("Количество");
        controls.Children.Add(amount);
        // Тип урона выбирается только для монстров: у них есть иммунитеты, сопротивления и уязвимости.
        var damageTypes = new[] { "Тип урона", "Дробящий", "Колющий", "Рубящий", "Кислота", "Холод", "Огонь", "Силовое поле", "Электричество", "Некротическая энергия", "Яд", "Психический", "Излучение", "Звук" };
        ComboBox? damageType = null;
        if (member.MonsterId is not null)
        {
            damageType = Select(damageTypes, "Тип урона");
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
            member.HitPoints = (int)Math.Min(maxHealth, (long)health + value);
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
            var appliedDamage = value;
            var selectedType = damageType is { SelectedIndex: > 0 } ? damageTypes[damageType.SelectedIndex] : "";
            var sourceMonster = member.MonsterId is Guid mid ? _monsters.FirstOrDefault(m => m.Id == mid) : null;
            if (sourceMonster is not null && selectedType.Length > 0)
            {
                bool HasType(string list) => list.Split(',', ';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Any(item => item.Contains(selectedType, StringComparison.OrdinalIgnoreCase));
                if (HasType(sourceMonster.DamageImmunities)) appliedDamage = 0;
                else if (HasType(sourceMonster.Resistances)) appliedDamage = value / 2;
                else if (HasType(sourceMonster.Vulnerabilities)) appliedDamage = (int)Math.Min(int.MaxValue, (long)value * 2);
            }
            // Урон сначала снимает временные хиты, остаток идёт в обычные хиты.
            var absorbedByTemp = Math.Min(Math.Max(0, member.TempHitPoints), appliedDamage);
            member.TempHitPoints = Math.Max(0, member.TempHitPoints) - absorbedByTemp;
            var damageToHealth = appliedDamage - absorbedByTemp;
            var hitPointsLeft = (int)Math.Max(0L, (long)health - damageToHealth);
            member.HitPoints = hitPointsLeft;
            // Урон по участнику с концентрацией требует спасброска Телосложения.
            if (member.Concentrating && appliedDamage > 0)
                ShowConcentrationToast(member, appliedDamage, hitPointsLeft);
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
            encounter.Heroes.Remove(member);
            encounter.Monsters.Remove(member);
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
