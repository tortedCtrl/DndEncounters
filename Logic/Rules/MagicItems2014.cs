using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

internal static class MagicItems2014
{
    internal static readonly IReadOnlyList<HomebrewMagicItem> Cards = Load();
    internal static readonly IReadOnlyList<HomebrewMagicItem> Options = Cards.SelectMany(m => Expand(m)).ToArray();

    private static HomebrewMagicItem[] Load()
    {
        var assembly = typeof(MagicItems2014).Assembly;
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("MagicItems2014.", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<HomebrewMagicItem>(stream,options) ?? throw new JsonException(name);
            }).OrderBy(m=>m.Name).ToArray();
    }

    private static IEnumerable<HomebrewMagicItem> Expand(HomebrewMagicItem item, string? legacyBase = null)
    {
        if (item.Forms.Length == 0 && item.Bases.Length == 0) { yield return item; yield break; }
        foreach (var form in item.Forms.DefaultIfEmpty())
        foreach (var basis in legacyBase == null ? item.Bases.DefaultIfEmpty(item.BaseItem) : new[] { legacyBase })
        {
            var effects = (item.Effects?.Effects ?? []).Concat(form?.Effects ?? []).ToList();
            yield return new HomebrewMagicItem
            {
                Id = item.Bases.Length == 0 ? form?.Id ?? item.Id : VariantId(form?.Id ?? item.Id, basis!), Number = item.Number, Edition = item.Edition,
                Name = string.Join(" · ", new[] { item.Name,form?.Title,item.Bases.Length > 0 ? basis : null }
                    .Where(s=>!string.IsNullOrEmpty(s))),
                WornHitPoints = item.WornHitPoints, HitPointsPerLevel = item.HitPointsPerLevel,
                HitPointsWhileAttuned = item.HitPointsWhileAttuned, WearToCast = item.WearToCast,
                Powers = item.Powers, RequiredClasses = item.RequiredClasses, ItemDc = item.ItemDc,
                Category = item.Category, BaseItem = basis, Rarity = form?.Rarity ?? item.Rarity,
                RequiresAttunement = item.RequiresAttunement, AttunementCondition = item.AttunementCondition,
                EnglishName = item.EnglishName, Source = item.Source, SourceUrl = item.SourceUrl,
                Header = item.Header, Price = item.Price, Weight = item.Weight, Description = item.Description,
                Activation = item.Activation, MaxCharges = item.MaxCharges, Recharge = item.Recharge,
                Spells = item.Spells, Rules = item.Rules, References = item.References, Recovery = item.Recovery,
                Effects = effects.Count == 0 ? null : new(false,effects), Consumable = item.Consumable,
                WeaponBonus = form?.WeaponBonus ?? item.WeaponBonus, Minimum = form?.Minimum ?? item.Minimum,
                CappedAbility = form?.CappedAbility ?? item.CappedAbility, NegateCritical = item.NegateCritical, FullDexterity = item.FullDexterity,
                UnarmoredOnly = item.UnarmoredOnly, UnarmoredBase = item.UnarmoredBase,
                GrantedSpell = item.GrantedSpell, MatchSpeed = item.MatchSpeed, BowDamage = item.BowDamage
            };
        }
    }

    private static Guid VariantId(Guid template, string basis)
    {
        var key = System.Text.Encoding.UTF8.GetBytes($"{template:D}/{basis}");
        return new Guid(System.Security.Cryptography.SHA256.HashData(key).AsSpan(0,16));
    }

    // Saved equipment contains a snapshot. Refresh only older, incomplete official cards.
    internal static void Refresh(Gear gear)
    {
        if (gear.Magic is not { Edition:2014 } old) return;
        if (old.Number == 96)
        {
            gear.Magic = Cards.Single(m => m.Number == 96);
            return;
        }
        if (old.Spells.Count > 0 && old.Number is not (43 or 86 or 300)) return;
        var updated = Options.FirstOrDefault(m => m.Number == old.Number &&
            (m.Spells.Count > 0 || m.HitPointsPerLevel > 0) && m.BaseItem == old.BaseItem &&
            (m.Id == old.Id || m.Name == old.Name));
        if (updated == null && old.Number is 6443 or 6471)
            updated = Expand(Cards.Single(m => m.Number == old.Number), old.BaseItem).Single();
        if (updated != null) gear.Magic = updated;
    }

    internal static IEnumerable<ArtifactPower> DirectPowers(Gear gear) =>
        (gear.Magic?.Powers ?? []).Where(p => p.Mode == ArtifactMode.Direct &&
            p.Rows.Count == 1 && p.Rows[0].Spell != null);

    internal static HomebrewSpell? Spell(Gear gear, ChargedSpell entry) =>
        gear.Spells.Find(x => x.Id == entry.Spell.Id) ??
        (gear.Magic?.Edition == 2014 ? SpellBook2014.Cards.FirstOrDefault(x => x.Id == entry.Spell.Id) : null);

    internal static readonly string[] Planes = ["Вода","Воздух","Земля","Огонь"];

    internal static bool IsRing(Gear g) => g.Magic is { Edition:2014, Number:96 };

    internal static bool RingActive(Gear g) => IsRing(g) && g.Worn && g.Attuned && Planes.Contains(g.RingPlane);

    internal static bool Granted(Gear g, ChargedSpell spell) =>
        !IsRing(g) || Planes.Contains(g.RingPlane) &&
        (spell.RequiredPlane == null || g.RingUnlocked && spell.RequiredPlane == g.RingPlane);

    internal static bool Ready(CharacterSheet sheet, Gear gear, ChargedSpell entry, bool automatic) =>
        Granted(gear,entry) && (entry.RequiresSpell == 0 || sheet.Active.Any(p => p.BookId == entry.RequiresSpell)) &&
        (!automatic || (!entry.OncePerDawn || !gear.SpentItemSpells.Contains(entry.Spell.Id)) &&
            (entry.Cost == 0 || gear.Item.MaxCharges - gear.Used >= entry.Cost));

    internal static bool CanCast(Gear gear) => gear.Magic is not { Edition:2014 } item || item.Category switch
    {
        "Посох" or "Волшебная палочка" or "Жезл" or "Оружие" => gear.Held,
        "Кольцо" or "Доспех" => gear.Worn,
        _ => !item.WearToCast || gear.Worn
    };

    internal static bool MayAttune(CharacterSheet sheet, HomebrewItem item)
    {
        if (item is not HomebrewMagicItem { Edition:2014 } m) return true;
        if (ClassAbilities2014.Level(sheet,"Изобретатель") >= 14 || ClassAbilities2014.Level(sheet,"Вор") >= 13)
            return true;
        if (m.RequiredClasses.Length > 0) return sheet.Classes.Any(c=>m.RequiredClasses.Contains(c.Name));
        if (m.AttunementCondition == "заклинателем")
            return sheet.Spells.Count > 0 || sheet.Classes.Any(c=>c.Magic != ClassMagic.None &&
                (c.Slots().Any(n=>n>0) || c.Magic == ClassMagic.Pact)) || OriginRules2014.Magic(sheet).Any();
        return true;
    }

    internal static bool Active(Gear g) => g.Magic is { Edition:2014 } item &&
        !item.Consumable && (!item.RequiresAttunement || g.Attuned) && Loadout2014.Equipped(g);

    internal static string Consume(CharacterSheet sheet, Gear gear, SheetAutomation auto)
    {
        if (gear.Magic is not { Consumable:true } item || !sheet.Gear.Contains(gear) ||
            gear.Quantity < 1 || Life2014.Dead(sheet)) throw new ArgumentException("Предмет недоступен.");
        var report = new List<string> { item.Name };
        if (auto.Effects)
        {
            var stats = new HeroStats(sheet);
            var effects = item.ActivationEffects(gear.Attuned).ToList();
            foreach (var (ability,value) in item.Minimum)
                if (stats.Abilities[ability] < value)
                    effects.Add(new() { Parameter=SelfParameter.Ability,Choice=ability,Operation=SelfOperation.Set,Amount=new(value) });
            if (item.MatchSpeed != null)
                effects.Add(new() { Parameter=SelfParameter.Speed,Choice=item.MatchSpeed,Operation=SelfOperation.Set,Amount=new(stats.WalkingSpeed) });
            if (item.GrantedSpell > 0)
            {
                var spell = SpellBook2014.ByNumber[item.GrantedSpell];
                effects.AddRange(spell.ForCaster(sheet,spell.Level).Effects);
                report.Add(spell.Name);
            }
            if (effects.Count != 0 || item.GrantedSpell > 0)
            {
                stats.Activate(item.Id,item.Name,false,effects,report:report,bookId:item.GrantedSpell);
                if (effects.Any(e=>e.Parameter==SelfParameter.Healing))
                    report.Add($"Хиты {sheet.Current}/{stats.Maximum}");
            }
            else report.Add(item.Description);
        }
        else report.Add("Примените эффект вручную");
        if (auto.ItemCharges)
        {
            if (--gear.Quantity == 0) sheet.Gear.Remove(gear);
            report.Add($"Осталось {gear.Quantity}");
        }
        else report.Add("Расход вручную");
        return string.Join("\n",report);
    }

    internal static int Recover(Gear gear)
    {
        if (gear.Magic?.Recovery is not {} amount || gear.Used <= 0) return 0;
        int restored = Math.Clamp(amount.Constant + Enumerable.Range(0,amount.DiceCount)
            .Sum(_=>Random.Shared.Next(1,amount.DieSides+1)),0,gear.Used);
        gear.Used -= restored;
        return restored;
    }
}
