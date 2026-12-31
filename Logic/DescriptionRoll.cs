using System.Text.RegularExpressions;

namespace DndEncounters;

internal sealed record DescriptionRoll(bool Attack, SpellRoll Roll, int? Threshold = null)
{
    private const string Hit = " к попаданию";
    internal static DescriptionRoll? Recharge(int sides, int threshold)
    {
        if (!SpellRoll.Sides.Contains(sides) || threshold < 1 || threshold > sides) return null;
        return new(false, new SpellRoll(SpellRollKind.Damage, new EffectAmount(0, DiceCount: 1, DieSides: sides)), threshold);
    }

    internal double Chance => Threshold is int min ? (Roll.Amount.DieSides - min + 1d) / Roll.Amount.DieSides : 0;
    internal bool Recharged(long result) => Threshold is int min && result >= min && result <= Roll.Amount.DieSides;

    internal static DescriptionRoll? Parse(string text)
    {
        var value = text.Trim().Replace('−', '-');
        if (value.StartsWith("Перезарядка ", StringComparison.OrdinalIgnoreCase))
        {
            var m = Regex.Match(value, @"^Перезарядка ([0-9]{1,2})(?:[–-]([0-9]{1,2}))?(?: \(к([0-9]{1,2})\))?$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            int sides = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 6;
            int min = int.Parse(m.Groups[1].Value);
            int max = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : min;
            return max == sides ? Recharge(sides, min) : null;
        }
        if (value.EndsWith(Hit, StringComparison.OrdinalIgnoreCase))
        {
            var bonus = value[..^Hit.Length];
            if (!bonus.StartsWith('+') && !bonus.StartsWith('-')) return null;
            return FromInput(true, bonus);
        }
        var parts = value.Split(" · ",2);
        var parsed = FromInput(false,parts[0]);
        if (parts.Length == 1 || parsed == null) return parsed;
        if (parts[1] == "Лечение") return parsed with { Roll = parsed.Roll with { Kind = SpellRollKind.Healing } };
        return DamageTypes.Parse(parts[1]) is {} type ? parsed with { Roll = parsed.Roll with { DamageType = type } } : null;
    }

    internal static DescriptionRoll? FromInput(bool attack, string text)
    {
        var value = text.Trim().Replace('−', '-');
        int count = 1, sides = 20;
        if (!attack)
        {
            var match = Regex.Match(value, @"^([0-9]{1,4})[кКdD]([0-9]{1,2})\s*([+-]\s*[0-9]{1,10})?$");
            if (!match.Success) return null;
            count = int.Parse(match.Groups[1].Value);
            sides = int.Parse(match.Groups[2].Value);
            value = match.Groups[3].Success ? match.Groups[3].Value.Replace(" ", "") : "0";
        }
        if (!int.TryParse(value, out var modifier)) return null;
        var roll = new SpellRoll(SpellRollKind.Damage, new EffectAmount(modifier, DiceCount: count, DieSides: sides));
        return roll.ValidationError() == null ? new(attack, roll) : null;
    }

    internal static (int Value,string Report)? CombatAmount(string? input,bool signed = false)
    {
        if (int.TryParse(input,out var fixedValue)) return signed || fixedValue >= 0 ? (fixedValue,"") : null;
        if (FromInput(false,input ?? "") is not {} formula) return null;
        var (dice,total) = formula.Roll.Roll();
        if (total > int.MaxValue) return null;
        int result = (int)(signed ? total : Math.Max(0,total));
        string values = dice.Length <= 20 ? $" · кости [{string.Join(", ",dice)}]" : "";
        return (result,$"{input}{values} → {result}");
    }

    internal string Markup()
    {
        var a = Roll.Amount;
        if (Threshold is int min)
        {
            var range = min == a.DieSides ? min.ToString() : $"{min}–{a.DieSides}";
            var die = a.DieSides == 6 ? "" : $" (к{a.DieSides})";
            return $"**Перезарядка {range}{die}**";
        }
        if (Attack) return $"**{FormatModifier(a.Constant)}{Hit}**";
        var average = Math.Max(0L, a.DiceCount * (a.DieSides + 1) / 2L + a.Constant);
        var modifier = a.Constant == 0 ? "" : FormatModifier(a.Constant);
        var suffix = Roll.Kind == SpellRollKind.Healing ? " · Лечение" :
            Roll.DamageType is {} type ? " · " + DamageTypes.All.First(x => x.Type == type).Name : "";
        return $"{average} (**{a.DiceCount}к{a.DieSides}{modifier}{suffix}**)";
    }
}
