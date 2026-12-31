using System.Text.RegularExpressions;
using static DndEncounters.SelfParameter;

namespace DndEncounters;

internal enum EffectInput { Adjustment, Quantity, Protection, Conditions, Choice, Named }
internal enum EffectScope { Self, Permanent, Item, Outcome, Conditions }

internal sealed record EffectSpec(string Title, EffectInput Input = EffectInput.Adjustment, string[]? Choices = null);

internal static class SelfEffects
{
    internal static readonly IReadOnlyDictionary<SelfParameter, EffectSpec> Parameters =
        new Dictionary<SelfParameter, EffectSpec>
        {
            [ArmorClass] = new("Класс доспеха (КД)"),
            [Damage] = new("Урон себе", EffectInput.Quantity),
            [Healing] = new("Лечение себя", EffectInput.Quantity),
            [MaxHitPoints] = new("Максимум хитов"),
            [TemporaryHitPoints] = new("Временные хиты", EffectInput.Quantity),
            [Resistance] = new("Сопротивление урону", EffectInput.Protection),
            [Vulnerability] = new("Уязвимость к урону", EffectInput.Protection),
            [Immunity] = new("Иммунитет к урону", EffectInput.Protection),
            [ConditionImmunity] = new("Иммунитет к состояниям", EffectInput.Conditions),
            [GainCondition] = new("Состояние", EffectInput.Conditions),
            [RemoveCondition] = new("Снять состояние", EffectInput.Conditions),
            [Ability] = new("Характеристика", Choices: MonsterRules.AbilityNames),
            [Size] = new("Размер", EffectInput.Choice,
                [.. CreatureChoices.Sizes, "На одну категорию больше", "На одну категорию меньше"]),
            [Speed] = new("Скорость, фт.", Choices: ["Ходьба", "Полёт", "Плавание", "Лазание", "Копание"]),
            [Sense] = new("Чувства, фт.", Choices: ["Тёмное зрение", "Слепое зрение", "Истинное зрение", "Чувство вибрации"]),
            [Initiative] = new("Инициатива"),
            [Proficiency] = new("Бонус мастерства"),
            [Save] = new("Спасбросок", Choices: ["Все", .. MonsterRules.AbilityNames]),
            [Skill] = new("Навык", Choices: ["Все", .. MonsterRules.SkillAbilities.Keys.Order()]),
            [AbilityCheck] = new("Проверка характеристики", Choices: ["Все", .. MonsterRules.AbilityNames]),
            [PassivePerception] = new("Пассивное восприятие"),
            [HitBonus] = new("Попадание · оружие и заклинания"),
            [Attack] = new("Попадание · оружие"),
            [WeaponDamageDice] = new("Количество костей урона оружия"),
            [SpellDamageDice] = new("Количество костей урона заклинания"),
            [DamageBonus] = new("Бонус к урону"),
            [SpellAttack] = new("Попадание · заклинания"),
            [SpellSaveDc] = new("СЛ спасброска от заклинаний"),
            [Reach] = new("Досягаемость, фт."),
            [Custom] = new("Свой числовой параметр"),
            [Language] = new("Язык", EffectInput.Named),
            [SkillProficiency] = new("Владение навыком", EffectInput.Choice, [.. MonsterRules.SkillAbilities.Keys.Order()]),
            [SaveProficiency] = new("Владение спасброском", EffectInput.Choice, MonsterRules.AbilityNames),
            [ToolProficiency] = new("Владение инструментом", EffectInput.Named),
            [WeaponProficiency] = new("Владение оружием", EffectInput.Named),
            [ArmorProficiency] = new("Владение доспехами", EffectInput.Named),
            [OtherProficiency] = new("Другое владение", EffectInput.Named),
            [SaveAdvantage] = new("Преимущество на спасбросок", EffectInput.Choice, ["Все", .. MonsterRules.AbilityNames]),
            [SaveAdvantageVsEffect] = new("Преимущество против эффектов", EffectInput.Choice, ["Все", .. MonsterRules.AbilityNames]),
            [FirstRoundPriority] = new("Первый ход", EffectInput.Choice, ["Только в первом раунде"])
        };

    internal static readonly IReadOnlyDictionary<ItemTrigger, string> Triggers =
        new Dictionary<ItemTrigger, string>
        {
            [ItemTrigger.Worn] = "Пока надето",
            [ItemTrigger.Held] = "Пока в руках",
            [ItemTrigger.Carried] = "Пока при себе",
            [ItemTrigger.Attuned] = "Пока настроено",
            [ItemTrigger.Activated] = "При активации"
        };

    internal static bool RequiresActivation(SelfParameter parameter) =>
        parameter is Damage or Healing or TemporaryHitPoints or GainCondition or RemoveCondition;

    internal static EffectAmount? ParseAmount(string? input, string? modifier)
    {
        var value = input?.Trim() ?? "";
        if (ParseInt(value) is int number) return new(number, modifier);
        var match = Regex.Match(value, @"^([0-9]+)[кКdD]([0-9]+)(?:\s*([+-])\s*([0-9]+))?$");
        if (!match.Success || ParseInt(match.Groups[1].Value) is not int count ||
            ParseInt(match.Groups[2].Value) is not int sides || count < 1 || sides < 2) return null;
        var extra = match.Groups[3].Success ? ParseInt(match.Groups[3].Value + match.Groups[4].Value) : 0;
        return extra is int constant ? new(constant, modifier, count, sides) : null;
    }

    internal static string AmountText(EffectAmount amount)
    {
        if (amount.DiceCount == 0) return amount.Constant.ToString();
        return $"{amount.DiceCount}к{amount.DieSides}" +
            (amount.Constant == 0 ? "" : $" {(amount.Constant > 0 ? "+" : "-")} {Math.Abs((long)amount.Constant)}");
    }

    internal static string? ValidationError(IReadOnlyList<SelfEffect>? effects, EffectScope scope = EffectScope.Self)
    {
        if (effects == null) return "Не удалось прочитать эффекты.";
        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            if (effect == null || !Parameters.TryGetValue(effect.Parameter, out var spec))
                return $"Неизвестный параметр в эффекте № {i + 1}.";
            if (scope == EffectScope.Item ? effect.When == null || !Triggers.ContainsKey(effect.When.Value) : effect.When != null)
                return $"Проверьте условие действия эффекта № {i + 1}.";
            if (scope is EffectScope.Permanent or EffectScope.Item && effect.When != ItemTrigger.Activated && RequiresActivation(effect.Parameter))
                return $"Эффект № {i + 1} · {spec.Title} нельзя применять постоянно.";
            if (scope == EffectScope.Conditions && effect.Parameter is not (GainCondition or RemoveCondition))
                return "Выберите наложение или снятие состояния.";
            if (effect.ConditionEnds != null && (effect.Parameter != GainCondition || effect.ConditionEnds.Any(p =>
                p.Value is not { Valid:true } || effect.Conditions?.Contains(p.Key) != true)))
                return $"Проверьте условия снятия в эффекте № {i+1}.";
            if (Check(effect, spec) is { } error) return $"Эффект № {i + 1} · {spec.Title}. {error}";
        }
        return null;
    }

    private static string? Check(SelfEffect effect, EffectSpec spec)
    {
        if (effect.Parameter == Custom || spec.Input == EffectInput.Named)
        {
            if (string.IsNullOrWhiteSpace(effect.Choice) || effect.Choice.Contains('\n') || effect.Choice.Contains('\r'))
                return "Укажите название.";
        }
        else if (spec.Choices != null ? !spec.Choices.Contains(effect.Choice) : effect.Choice != null)
            return "Выберите значение из списка.";

        var damage = effect.DamageTypes;
        if (damage == null || damage.Any(t => !Enum.IsDefined(t)) || damage.Distinct().Count() != damage.Length)
            return "Проверьте типы урона.";
        if (spec.Input == EffectInput.Protection)
        {
            if (damage.Length == 0) return "Выберите хотя бы один тип урона.";
        }
        else if (damage.Length > (effect.Parameter is Damage or DamageBonus ? 1 : 0))
            return "Лишние типы урона.";

        var conditions = effect.Conditions;
        if (conditions == null || conditions.Any(c => !CreatureChoices.Conditions.Contains(c)) ||
            conditions.Distinct().Count() != conditions.Length ||
            (conditions.Length > 0) != (spec.Input == EffectInput.Conditions))
            return "Проверьте выбор состояний.";

        if (spec.Input == EffectInput.Adjustment
            ? effect.Operation == SelfOperation.None || !Enum.IsDefined(effect.Operation)
            : effect.Operation != SelfOperation.None)
            return "Проверьте способ изменения.";
        if (spec.Input is not (EffectInput.Adjustment or EffectInput.Quantity))
            return effect.Amount == null ? null : "Число для этого параметра не требуется.";
        if (effect.Amount is not { } amount || amount.DiceCount < 0 ||
            (amount.DiceCount == 0 ? amount.DieSides != 0 : amount.DieSides < 2))
            return "Введите целое число или бросок, например 2к6 + 3.";
        if (amount.Modifier != null && !MonsterRules.AbilityNames.Contains(amount.Modifier))
            return "Проверьте характеристику для модификатора.";
        if (amount.DiceCount == 0 && amount.Constant < 0 && effect.Operation != SelfOperation.Set)
            return "Укажите число без минуса.";
        return null;
    }

    internal static string Describe(IEnumerable<SelfEffect> effects, string title, bool external = false) =>
        title + "\n" + string.Join("\n", effects.Select(e =>
            "• " + (e.When is { } trigger ? Triggers[trigger] + " · " : "") + DescribeOne(e,external)));

    private static string DescribeOne(SelfEffect effect, bool external)
    {
        var spec = Parameters[effect.Parameter];
        var label = effect.Parameter == Custom ? effect.Choice! : spec.Title;
        if (external && effect.Parameter is Damage or Healing) label = effect.Parameter == Damage ? "Урон" : "Лечение";
        var damage = string.Join(", ", effect.DamageTypes.Select(t => DamageTypes.All.First(d => d.Type == t).Name));
        if (spec.Input == EffectInput.Protection) return $"{label} — {damage}";
        if (effect.OnTarget is bool target) label += target ? " · цель" : " · на себя";
        if (spec.Input == EffectInput.Conditions) return $"{label} — " + string.Join(", ",effect.Conditions.Select(name =>
            effect.ConditionEnds?.GetValueOrDefault(name) is {} end ? $"{name} ({end.Label})" : name));
        if (spec.Input is EffectInput.Choice or EffectInput.Named) return $"{label} — {effect.Choice}";
        if (spec.Choices != null) label += $" ({effect.Choice})";
        if (damage.Length > 0) label += $" ({damage})";
        var amount = effect.Amount!;
        var value = AmountText(amount);
        if (amount.Modifier != null)
        {
            var ability = amount.Modifier switch
            {
                "Сила" => "Силы", "Ловкость" => "Ловкости", "Телосложение" => "Телосложения",
                "Интеллект" => "Интеллекта", "Мудрость" => "Мудрости", "Харизма" => "Харизмы",
                _ => amount.Modifier
            };
            value += $" + мод. {ability}";
        }
        return effect.Operation switch
        {
            SelfOperation.Set => $"{label} = {value}",
            SelfOperation.Increase => $"{label} — увеличить на {value}",
            SelfOperation.Decrease => $"{label} — уменьшить на {value}",
            _ => $"{label} — {value}"
        };
    }
}
