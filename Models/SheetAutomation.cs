namespace DndEncounters;

public sealed record SheetAutomation(
    bool Effects = true,
    bool CheckResults = true,
    bool AutomaticSuccess = false,
    bool SpellSlots = true,
    bool FeatUses = true,
    bool ItemCharges = true,
    bool RiseAfterSaves = true);
