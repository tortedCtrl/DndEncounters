using System.Text.Json.Serialization;

namespace DndEncounters;

public sealed class HeroClass
{
    public string Name { get; set; } = "";
    public HomebrewClass? Custom { get; set; }
    public string Subclass { get; set; } = "";
    // Значения костей до модификатора Телосложения. Первая кость первого класса полная.
    public List<int> Dice { get; set; } = [];
    public int Spent { get; set; }
    public bool Approved { get; set; }
    internal int Level => Dice.Count;
    internal ClassArticle? Article => Custom == null ? ClassCatalog.Articles.FirstOrDefault(x => x.Profile.Name == Name) : null;
    internal ClassProfile Profile => Custom?.Template ?? Article!.Profile;
    internal int Die => Custom?.EffectiveDie ?? Profile.HitDie;
    internal HomebrewSubclass? Specialization => Custom?.Subclasses.Find(x => x.Name == Subclass);
    internal ClassSpecialization? Official => Article?.Subclasses.FirstOrDefault(x => x.Name == Subclass);
    internal ClassMagic Magic => Specialization?.Magic ?? Custom?.EffectiveMagic ??
        (Official is { Magic: not ClassMagic.None } sub ? sub.Magic : Profile.Magic);
    internal string Casting => Custom?.CastingAbility is { Length: > 0 } a ? a :
        Magic == ClassMagic.Third ? "Интеллект" : Profile.CastingAbility;
    internal string Requirements => Custom != null ? (Custom.Multiclass.Length > 0 ? Custom.Multiclass : "Требования уточните у мастера") :
        Article!.Multiclass.Split('.')[0];
    internal int[] Slots()
    {
        var result = ClassRules2014.Slots(Magic, Level);
        for (var i = 0; i < 9; i++)
            result[i] = Specialization?.Levels[Level - 1].Slots[i] ?? Custom?.Levels[Level - 1].Slots[i] ?? result[i];
        return result;
    }
}

public sealed class Gear
{
    public HomebrewEquipment? Equipment { get; set; }
    public HomebrewMagicItem? Magic { get; set; }
    internal HomebrewItem Item => (HomebrewItem?)Equipment ?? Magic!;
    public int Quantity { get; set; } = 1;
    public bool Worn { get; set; }
    public bool Held { get; set; }
    public bool LeftHand { get; set; }
    public bool Paired { get; set; }
    public bool Attuned { get; set; }
    public int Used { get; set; }
    public string? RingPlane { get; set; }
    public bool RingUnlocked { get; set; }
    public HashSet<Guid> SpentItemSpells { get; set; } = [];
    public List<int> ChargeSeconds { get; set; } = [];
    public Dictionary<Guid, ArtifactResult> ArtifactResults { get; set; } = [];
    public string? OriginChoice { get; set; }
    public Guid? FromBackground { get; set; }
    public List<HomebrewSpell> Spells { get; set; } = [];
}

public sealed record ActivePower(Guid Id, string Name, bool Concentration, List<SelfEffect> Effects, int BookId = 0);
public sealed record ResourcePool(string Name, int Max, bool ShortRest);
public enum ScoreMethod { Manual, Standard, Buy, Roll }

public sealed class CharacterSheet : SaveRecord
{
    public int Edition { get; init; } = 2014;
    public Guid Revision { get; set; }
    public int WizardVersion { get; set; }
    public Dictionary<Guid, string> SpellClasses { get; set; } = [];
    public HashSet<Guid> AutomaticSpells { get; set; } = [];
    public int[] CreatedSlots { get; set; } = new int[9];
    public int Step { get; set; }
    public Dictionary<string, string> Fields { get; set; } = [];
    public List<HeroClass> Classes { get; set; } = [];
    public HomebrewRace? Race { get; set; }
    public HomebrewBackground? Background { get; set; }
    public List<HomebrewFeat> Feats { get; set; } = [];
    public List<Gear> Gear { get; set; } = [];
    public List<HomebrewSpell> Spells { get; set; } = [];
    public HashSet<Guid> Prepared { get; set; } = [];
    public int[][]? ScoreDice { get; set; }
    public ScoreMethod Method { get; set; }
    public int[] Scores { get; set; } = [10, 10, 10, 10, 10, 10];
    public int[] Increases { get; set; } = new int[6];
    public HashSet<string> Saves { get; set; } = [];
    public HashSet<string> Skills { get; set; } = [];
    public HashSet<string> Expertise { get; set; } = [];
    public List<ActivePower> Active { get; set; } = [];
    public Dictionary<string, int> Rolls { get; set; } = [];
    public Dictionary<string,ConditionEnd> ConditionEnds { get; set; } = [];
    public HashSet<string> Conditions { get; set; } = [];
    public int? Current { get; set; }
    public int Temporary { get; set; }
    public int Successes { get; set; }
    public int Failures { get; set; }
    public bool Inspired { get; set; }
    public bool Concentrating { get; set; }
    public List<int> Checks { get; set; } = [];
    public int[] UsedSlots { get; set; } = new int[9];
    public int[] UsedPact { get; set; } = new int[9];
    public Dictionary<string, int> Used { get; set; } = [];
    public List<ResourcePool> ExtraPools { get; set; } = [];
    public bool NaturalRecoveryUsed { get; set; }
    public bool ArcaneRecoveryUsed { get; set; }
    internal int Level => Classes.Sum(c => c.Level);
    internal string Get(string key) => Fields.GetValueOrDefault(key) ?? "";
    internal int Number(string key, int fallback = 0) => int.TryParse(Get(key), out int n) ? n : fallback;

    internal bool Valid() => Edition == 2014 && Fields != null && Scores is { Length: 6 } && Increases is { Length: 6 } &&
        SpellClasses != null && AutomaticSpells != null && CreatedSlots is { Length: 9 } && CreatedSlots.All(n => n >= 0) && UsedSlots is { Length: 9 } && UsedPact is { Length: 9 } && Enum.IsDefined(Method) &&
        Scores.All(n => n is >= 1 and <= 30) && UsedSlots.Concat(UsedPact).All(n => n >= 0) &&
        Classes != null && Classes.All(c => c?.Dice is { Count: > 0 and <= 20 } &&
            (c.Custom != null ? c.Custom.ValidationError() == null : c.Article != null) &&
            c.Spent >= 0 && c.Spent <= c.Level && c.Dice.All(n => n >= 1 && n <= c.Die)) && Level <= 20 &&
        Race?.ValidationError() == null && Background?.ValidationError() == null &&
        Feats != null && Feats.All(f => f != null && f.ValidationError() == null) &&
        Spells != null && Spells.All(s => s != null && s.ValidationError() == null) &&
        Gear != null && Gear.All(g => g?.Item != null && g.Item.ValidationError() == null && g.Quantity > 0 &&
            g.SpentItemSpells != null && ArtifactRules.ValidState(g) && g.Spells != null && g.Spells.All(s => s != null && s.ValidationError() == null)) &&
        Skills != null && Expertise != null && Saves != null && Prepared != null && Checks != null &&
        Rolls != null && Conditions != null && ConditionEnds != null && ConditionEnds.Values.All(e => e is { Valid:true }) && Used != null && ExtraPools != null && ExtraPools.All(p => p?.Max > 0 && !string.IsNullOrWhiteSpace(p.Name)) &&
        Active != null && Active.All(a => a?.Effects != null && SelfEffects.ValidationError(a.Effects) == null);
}
