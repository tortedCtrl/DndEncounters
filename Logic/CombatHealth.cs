namespace DndEncounters;

public readonly record struct ConcentrationRoll(int Die, int Bonus, int Difficulty)
{
    public int Total => Die + Bonus;
    public bool Success => Total >= Difficulty;
}

public readonly record struct ConcentrationCheck(int Damage, int Difficulty, ConcentrationRoll? Roll, bool AtZeroHitPoints);

public static class CombatHealth
{
    public static (int Current, int Maximum) NormalizeHitPoints(EncounterMember member, int? fallbackMaximum = null)
    {
        var health = member.HitPoints ?? 0;
        var maximum = Math.Max(0, member.MaxHitPoints ?? fallbackMaximum ?? health);
        health = Math.Clamp(health, 0, maximum);
        member.MaxHitPoints = maximum;
        member.HitPoints = health;
        return (health, maximum);
    }

    public static (int Minimum, int Maximum) HitPointRange(Monster monster)
    {
        var count = Math.Max(0, monster.HitDiceCount ?? 0);
        var sides = CombatRules.ParseDieSides(monster.HitDie);
        var modifier = monster.HitPointModifier ?? 0;
        return (Math.Max(1, count + modifier), Math.Max(1, count * sides + modifier));
    }

    public static void RollHitPoints(EncounterMember member, Monster monster)
    {
        var count = Math.Max(0, monster.HitDiceCount ?? 0);
        var sides = CombatRules.ParseDieSides(monster.HitDie);
        var rolled = Enumerable.Range(0, count).Sum(_ => Random.Shared.Next(1, sides + 1));
        SetHitPoints(member, Math.Max(1, rolled + (monster.HitPointModifier ?? 0)));
    }

    public static void SetHitPoints(EncounterMember member, int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        member.HitPoints = value;
        member.MaxHitPoints = value;
    }

    public static void Heal(EncounterMember member, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var (health, maximum) = NormalizeHitPoints(member);
        member.HitPoints = (int)Math.Min(maximum, (long)health + amount);
    }

    // Возвращает данные для уведомления. Как и прежде, концентрацией управляет пользователь.
    public static ConcentrationCheck? ApplyDamage(EncounterMember member, int amount, Monster? monster = null, DamageType? damageType = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var (health, _) = NormalizeHitPoints(member);
        if (monster is not null && damageType is { } type)
        {
            amount = monster.ModifierFor(type) switch
            {
                DamageModifier.Immunity => 0,
                DamageModifier.Resistance => amount / 2,
                DamageModifier.Vulnerability => (int)Math.Min(int.MaxValue, (long)amount * 2),
                _ => amount
            };
        }

        var temporary = Math.Max(0, member.TempHitPoints);
        var absorbed = Math.Min(temporary, amount);
        member.TempHitPoints = temporary - absorbed;
        member.HitPoints = Math.Max(0, health - (amount - absorbed));
        if (!member.Concentrating || amount == 0) return null;

        var difficulty = GameRules.ConcentrationDifficulty(amount);
        ConcentrationRoll? roll = null;
        if (monster is not null)
        {
            var bonus = MonsterRules.AbilityModifier(monster.Abilities.GetValueOrDefault("Телосложение", 10));
            if (monster.SavingThrows.Contains("Телосложение"))
                bonus += monster.ProficiencyBonus;
            roll = new ConcentrationRoll(Random.Shared.Next(1, 21), bonus, difficulty);
        }
        return new ConcentrationCheck(amount, difficulty, roll, member.HitPoints == 0);
    }
}
