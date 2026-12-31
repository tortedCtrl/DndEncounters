namespace DndEncounters;

public sealed record SheetAutomation(
    bool Effects = true,
    bool CheckResults = true,
    bool AutomaticSuccess = false,
    bool SpellSlots = true,
    bool FeatUses = true,
    bool ItemCharges = true,
    bool RiseAfterSaves = true,
    bool WildMagic = true,
    bool RisingWildMagic = false,
    bool ResetWildMagic = true,
    Guid WildMagicEpoch = default,
    bool RollConcentration = false,
    bool CombatDamage = false,
    bool HeroConditionSaves = true,
    bool MonsterConditionSaves = true);
