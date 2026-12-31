namespace DndEncounters;

/// <summary>Правила боя: участники, инициатива, порядок ходов.</summary>
public static class CombatRules
{
    public static int ParseDieSides(string die) =>
        int.TryParse(die.Trim().TrimStart('d', 'D'), out var sides) && sides > 0 ? sides : 8;

    public static bool ContainsHero(IEnumerable<EncounterMember> heroes, Guid? heroId) =>
        heroId.HasValue && heroes.Any(member => member.HeroId == heroId);

    // При равной инициативе сохраняем исходный порядок, герои идут до монстров.
    private static List<EncounterMember> ByInitiative(IEnumerable<EncounterMember> members) =>
        members.OrderByDescending(member => member.Initiative).ToList();

    public static List<EncounterMember> Combatants(CombatState combat) =>
        combat.Heroes.Concat(combat.Monsters)
            .OrderByDescending(m => combat.Round == 1 && m.Snapshot?.FirstRoundPriority == true)
            .ThenByDescending(m => m.Initiative).ToList();

    // Используем только при старте, загрузке старого боя или добавлении новых участников.
    // Пустой уровень и отсутствие карточки тоже фиксируются, чтобы не подменить их позднее.
    public static bool CaptureParticipants(CombatState combat, IReadOnlyList<Hero> heroes,
        IReadOnlyList<Monster> monsters, bool deferMissing = false)
    {
        var changed = false;
        foreach (var member in combat.Heroes.Concat(combat.Monsters))
        {
            if (member.Snapshot is not null) continue;
            var monster = member.MonsterId is Guid mid ? monsters.FirstOrDefault(m => m.Id == mid) : null;
            var hero = member.HeroId is Guid hid ? heroes.FirstOrDefault(h => h.Id == hid) : null;
            // При ошибке загрузки оставляем возможность восстановить данные из исправленной карточки.
            if (deferMissing && ((member.MonsterId.HasValue && monster is null) || (member.HeroId.HasValue && hero is null)))
                continue;
            member.MaxHitPoints ??= monster?.EffectiveHitPoints ?? hero?.MaxHitPoints ?? member.HitPoints;
            CaptureMember(member, monster, hero?.Level);
            if (hero?.Sheet != null && new HeroStats(hero.CopyForEditing().Sheet!).Effects.Any(e => e.Parameter == SelfParameter.FirstRoundPriority))
                member.Snapshot = member.Snapshot! with { FirstRoundPriority = true };
            changed = true;
        }
        return changed;
    }

    private static void CaptureMember(EncounterMember member, Monster? monster, int? heroLevel)
    {
        member.Snapshot = new CombatSnapshot(monster is null ? null : ModelCloner.CopyMonster(monster), heroLevel);
    }

    /// <summary>Возвращает true только при первом запуске боя.</summary>
    public static bool PrepareCombat(Encounter encounter)
    {
        if (encounter.Combat is { } existing)
        {
            SortTurns(existing);
            if (existing.CurrentTurn < 0 || existing.CurrentTurn >= existing.Heroes.Count + existing.Monsters.Count)
                existing.CurrentTurn = 0;
            return false;
        }

        var combat = new CombatState { TeamCount = encounter.TeamCount, Heroes = encounter.Heroes.Select(ModelCloner.CloneMember).ToList() };
        var counters = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var member in encounter.Monsters)
        {
            for (var i = 0; i < Math.Max(1, member.Count); i++)
            {
                var instance = ModelCloner.CloneMember(member);
                instance.Id = Guid.NewGuid();
                instance.Count = 1;
                var number = counters.GetValueOrDefault(member.Name) + 1;
                counters[member.Name] = number;
                instance.Name = $"{member.Name} {number}";
                combat.Monsters.Add(instance);
            }
        }
        RollAll(combat);
        SortTurns(combat);
        encounter.Combat = combat;
        return true;
    }

    public static void AdvanceTurn(CombatState combat)
    {
        var count = combat.Heroes.Count + combat.Monsters.Count;
        if (count == 0) return;
        if (combat.CurrentTurn == count - 1)
        {
            combat.CurrentTurn = 0;
            combat.Round++;
        }
        else
            combat.CurrentTurn++;
    }

    private static void RollForMember(EncounterMember member) =>
        member.Initiative = Random.Shared.Next(1, 21) + member.InitiativeBonus;

    private static void RollAll(CombatState combat)
    {
        foreach (var member in combat.Heroes.Concat(combat.Monsters))
            RollForMember(member);
    }

    public static void RollInitiative(CombatState combat) => UpdateTurnOrder(combat, () => RollAll(combat));

    public static bool AddCombatant(CombatState combat, EncounterMember member, Monster? monster = null, int? heroLevel = null)
    {
        if (ContainsHero(combat.Heroes, member.HeroId)) return false;
        CaptureMember(member, monster, heroLevel);
        RollForMember(member);
        var group = member.MonsterId is null ? combat.Heroes : combat.Monsters;
        UpdateTurnOrder(combat, () => group.Add(member));
        return true;
    }

    public static void SetInitiative(CombatState combat, EncounterMember member, int initiative) =>
        UpdateTurnOrder(combat, () => member.Initiative = initiative);

    public static void RemoveCombatant(CombatState combat, EncounterMember member)
    {
        UpdateTurnOrder(combat, () =>
        {
            combat.Heroes.Remove(member);
            combat.Monsters.Remove(member);
        });
    }

    private static void UpdateTurnOrder(CombatState combat, Action change)
    {
        // Запоминаем очередь до изменения: в сохранениях ход задан позицией, а не идентификатором.
        var before = Combatants(combat);
        change();
        SortTurns(combat);
        var after = Combatants(combat);

        // Если активного удалили, ход получает следующий оставшийся участник прежней очереди.
        // В конце очереди возвращаемся к первому без изменения номера раунда.
        for (var i = Math.Max(0, combat.CurrentTurn); i < before.Count; i++)
        {
            var index = after.FindIndex(member => member.Id == before[i].Id);
            if (index < 0) continue;
            combat.CurrentTurn = index;
            return;
        }
        combat.CurrentTurn = 0;
    }

    public static void SortTurns(CombatState combat)
    {
        combat.Heroes = ByInitiative(combat.Heroes);
        combat.Monsters = ByInitiative(combat.Monsters);
    }
}
