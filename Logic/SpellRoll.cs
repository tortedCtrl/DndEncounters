namespace DndEncounters;

public enum SpellRollKind { Damage, Healing }

public sealed record SpellRoll(SpellRollKind Kind, EffectAmount Amount, DamageType? DamageType = null)
{
    // Устанавливается при расчёте конкретного применения, исходная карточка остаётся неизменной.
    internal bool Maximum { get; init; }
    internal static readonly int[] Sides = [4, 6, 8, 10, 12, 20];
    internal const int MaxDice = 1000;

    internal string? ValidationError()
    {
        if (!Enum.IsDefined(Kind)) return "Выберите урон или лечение.";
        if (Kind == SpellRollKind.Healing && DamageType == null &&
            Amount is { DiceCount: 0, DieSides: 0, Constant: > 0, Modifier: null }) return null;
        if (Amount == null || Amount.DiceCount is < 1 or > MaxDice)
            return $"Количество костей должно быть от 1 до {MaxDice}.";
        if (!Sides.Contains(Amount.DieSides)) return "Выберите вид кости.";
        if (Amount.Modifier != null) return "Для броска укажите числовой модификатор.";
        if (DamageType is { } type && (Kind != SpellRollKind.Damage || !Enum.IsDefined(type)))
            return "Проверьте тип урона.";
        return null;
    }

    public string Label()
    {
        var title = Kind == SpellRollKind.Damage ? "Урон" : "Лечение";
        var type = DamageType is { } damage ? " · " + DamageTypes.All.First(d => d.Type == damage).Name : "";
        return $"{title} · {SelfEffects.AmountText(Amount)}{type}" + (Maximum ? " · максимум" : "");
    }

    public (int[] Dice, long Total) Roll()
    {
        if (ValidationError() is { } error) throw new InvalidOperationException(error);
        var dice = new int[Amount.DiceCount];
        for (var i = 0; i < dice.Length; i++)
            dice[i] = Maximum ? Amount.DieSides : Random.Shared.Next(1, Amount.DieSides + 1);
        return (dice, (long)dice.Sum() + Amount.Constant);
    }
}
