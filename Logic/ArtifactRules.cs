using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

public enum ArtifactMode { Direct, Dice, Charges, LegendaryCheck, LegendarySave }

// В старых сохранениях два равновероятных исхода хранились отдельным режимом.
internal sealed class ArtifactModeConverter : JsonConverter<ArtifactMode>
{
    public override ArtifactMode Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String) throw new JsonException();
        var value = reader.GetString();
        if (value == "Parity") return ArtifactMode.Dice;
        return Enum.TryParse<ArtifactMode>(value,true,out var mode) && Enum.IsDefined(mode) ? mode : throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, ArtifactMode value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

public sealed record ArtifactRow(int Through, string Text, List<SelfEffect> Effects,
    string Target = "", string Secondary = "", string Rounds = "", int Multiplier = 1,
    string Save = "", int Difficulty = 0, bool Half = false, string OnTurn = "", string OnAttack = "",
    [property:JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomebrewSpell? Spell = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Targeting? Targeting { get; init; }
    // У старой формулы кость была частью вычисления, а не самостоятельным лечением.
    [JsonPropertyName("LevelHealing"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LegacyHealing
    {
        get => false;
        init
        {
            if (!value) return;
            Effects?.RemoveAll(e => e?.Parameter == SelfParameter.Healing);
            if (string.IsNullOrWhiteSpace(Text)) Text = "Лечение союзника · рассчитайте вручную";
        }
    }
}

public sealed record ArtifactPower(string Name, [property:JsonConverter(typeof(ArtifactModeConverter))] ArtifactMode Mode, List<ArtifactRow> Rows)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int Cost { get; init; }
    public bool Equipped { get; init; }
    public bool StopOnRepeat { get; init; }
    public string Ability { get; init; } = "Все";
    internal bool Legendary => Mode is ArtifactMode.LegendaryCheck or ArtifactMode.LegendarySave;
}

public sealed record ArtifactResult(int Index, string Report, int Rounds = 0, bool Disabled = false)
{
    public Guid EffectId { get; init; } = Guid.NewGuid();
}

internal static class ArtifactRules
{
    internal static readonly string[] Modes = ["Без броска", "Случайный результат",
        "По числу зарядов · потратить все", "Легендарное сопротивление · проверка", "Легендарное сопротивление · спасбросок"];

    internal static string Caption(ArtifactPower p) => p.Name + " · " +
        (p.Mode == ArtifactMode.Dice ? $"к{p.Rows[^1].Through}" : Modes[(int)p.Mode]) +
        (p.Legendary ? " · " + p.Ability : "") + (p.Cost > 0 ? $" · расход {p.Cost}" : "") +
        (p.Equipped ? " · в экипировке" : "");

    internal static string Table(ArtifactPower p)
    {
        int start = 1;
        var lines = new List<string>();
        foreach (var r in p.Rows)
        {
            string key = start == r.Through ? start.ToString() : $"{start}–{r.Through}";
            start = r.Through+1;
            lines.Add(key + " · " + string.Join(" · ", new[] {r.Target,r.Text,r.Spell?.Name ?? "",r.Secondary,
                r.Rounds.Length > 0 ? $"Раунды {r.Rounds}" : "",r.Multiplier > 1 ? $"×{r.Multiplier}" : ""}
                .Where(t => t.Length > 0)));
            if (r.Save.Length > 0) lines.Add(SaveText(r));
            if (r.OnTurn.Length > 0) lines.Add("В начале хода · " + r.OnTurn);
            if (r.OnAttack.Length > 0) lines.Add("При атаке · " + r.OnAttack);
            if (r.Effects.Count > 0) lines.Add(SelfEffects.Describe(r.Effects,"Эффекты",r.Target.Length>0));
        }
        return string.Join("\n",lines);
    }

    internal static string? Validate(HomebrewMagicItem item)
    {
        if (item.ChargeLifetimeSeconds < 0 || item.ChargeLifetimeSeconds > 0 && item.MaxCharges == null)
            return "Для временных зарядов задайте максимум и положительный срок в секундах.";
        if (item.Powers == null || item.Powers.Any(p => p == null || p.Id == Guid.Empty || !Enum.IsDefined(p.Mode) ||
            string.IsNullOrWhiteSpace(p.Name) || p.Rows == null) ||
            item.Powers.DistinctBy(p => p.Id).Count() != item.Powers.Count)
            return "Укажите название каждого действия артефакта и проверьте список.";
        foreach (var p in item.Powers)
        {
            if (p.Cost < 0 || p.Cost > (item.MaxCharges ?? 0) || p.Mode == ArtifactMode.Charges && p.Cost != 0)
                return $"{p.Name} · проверьте расход и максимум зарядов.";
            if (p.Legendary)
            {
                if (p.Ability != "Все" && !MonsterRules.AbilityNames.Contains(p.Ability))
                    return $"{p.Name} · выберите характеристику.";
                continue;
            }
            int last = 0;
            foreach (var r in p.Rows)
            {
                if (r == null || r.Through <= last || r.Through > 10000 || r.Multiplier is < 1 or > 1000 ||
                    r.Text == null || r.Target == null || r.Secondary == null || r.Rounds == null)
                    return $"{p.Name} · границы строк должны возрастать от 1 до 10000. Множитель от 1 до 1000.";
                if (r.Save == null || r.OnTurn == null || r.OnAttack == null ||
                    (r.Save.Length > 0 ? !MonsterRules.AbilityNames.Contains(r.Save) || r.Difficulty < 1 || r.Target.Length == 0
                        : r.Difficulty != 0 || r.Half))
                    return $"{p.Name} · до {r.Through} · для спасброска укажите внешнюю цель, характеристику и положительную СЛ.";
                foreach (var formula in new[] { r.OnTurn, r.OnAttack })
                    if (formula.Length > 0 && SelfEffects.ParseAmount(formula,null) is not { DiceCount: > 0 and <= SpellRoll.MaxDice })
                        return $"{p.Name} · до {r.Through} · укажите формулу броска, например 2к6.";
                if (SelfEffects.ValidationError(r.Effects) is {} error) return $"{p.Name} · до {r.Through} · {error}";
                if (r.Effects.Any(e => e.Amount?.DiceCount > SpellRoll.MaxDice) ||
                    r.Effects.Count == 0 && r.Spell == null && string.IsNullOrWhiteSpace(r.Text))
                    return $"{p.Name} · добавьте описание, заклинание или эффект и проверьте количество костей.";
                if (r.Rounds.Length > 0 && (SelfEffects.ParseAmount(r.Rounds,null) is not {} duration ||
                    duration.DiceCount > SpellRoll.MaxDice || (long)duration.Constant + duration.DiceCount < 1))
                    return $"{p.Name} · длительность в раундах должна быть положительной, например 1 или 1к4.";
                if (r.Spell is {} spell && (spell.Id == Guid.Empty || spell.ValidationError() != null ||
                    spell.SelfCast?.Effects.Any(e => e.Amount?.DiceCount > SpellRoll.MaxDice) == true))
                    return $"{p.Name} · до {r.Through} · проверьте карточку заклинания.";
                last = r.Through;
            }
            if (last == 0 || p.Mode == ArtifactMode.Direct && last != 1 ||
                p.Mode == ArtifactMode.Charges && last != item.MaxCharges || p.Mode == ArtifactMode.Dice && last < 2)
                return $"{p.Name} · проверьте последнюю границу таблицы и число строк.";
        }
        return null;
    }

    internal static bool ValidState(Gear g) => g.ChargeSeconds != null && g.ArtifactResults != null &&
        g.ArtifactResults.Values.All(r => r != null && r.Report != null && r.Rounds >= 0) &&
        (g.Magic is not { ChargeLifetimeSeconds: > 0 } m ||
            g.Used >= 0 && g.ChargeSeconds.Count == m.MaxCharges - g.Used &&
            g.ChargeSeconds.All(n => n > 0 && n <= m.ChargeLifetimeSeconds));

    internal static void Spend(Gear g, int count)
    {
        if (count < 0 || count > (g.Item.MaxCharges ?? 0) - g.Used) throw new ArgumentException("Недостаточно зарядов.");
        if (g.Magic is { ChargeLifetimeSeconds: > 0 }) g.ChargeSeconds.RemoveRange(0,count);
        g.Used += count;
    }

    internal static void Gain(Gear g)
    {
        if (g.Used <= 0) return;
        g.Used--;
        if (g.Magic is { ChargeLifetimeSeconds: > 0 } m) g.ChargeSeconds.Add(m.ChargeLifetimeSeconds);
    }

    internal static void Advance(CharacterSheet sheet, Gear g, int seconds, bool round)
    {
        for (int i = g.ChargeSeconds.Count-1; i >= 0; i--)
            if ((g.ChargeSeconds[i] -= seconds) <= 0) { g.ChargeSeconds.RemoveAt(i); g.Used++; }
        if (!round) return;
        foreach (var (id,result) in g.ArtifactResults.ToArray())
        {
            if (result.Rounds == 1) End(sheet,g,id);
            else if (result.Rounds > 1) g.ArtifactResults[id] = result with { Rounds = result.Rounds-1 };
        }
    }

    internal static void End(CharacterSheet sheet, Gear g, Guid id)
    {
        if (g.ArtifactResults.Remove(id,out var result)) sheet.Active.RemoveAll(a => a.Id == result.EffectId);
    }

    internal static void Finish(CharacterSheet sheet, Gear gear, ArtifactPower power)
    {
        if (!gear.ArtifactResults.TryGetValue(power.Id,out var last)) return;
        End(sheet,gear,power.Id);
        if (power.StopOnRepeat && !last.Disabled)
            gear.ArtifactResults[power.Id] = new(last.Index,"Отключено до сброса.",Disabled:true);
    }

    internal static void EndEffect(CharacterSheet sheet, Guid effectId)
    {
        foreach (var gear in sheet.Gear)
        foreach (var power in gear.Magic?.Powers ?? [])
            if (gear.ArtifactResults.GetValueOrDefault(power.Id)?.EffectId == effectId)
            {
                Finish(sheet,gear,power);
                return;
            }
        sheet.Active.RemoveAll(a => a.Id == effectId);
    }

    internal static void RemoveGear(CharacterSheet sheet, Gear gear)
    {
        sheet.Gear.Remove(gear);
        foreach (var result in gear.ArtifactResults.Values) sheet.Active.RemoveAll(a=>a.Id==result.EffectId);
        if (!sheet.Gear.Any(x => x.Item.Id == gear.Item.Id)) sheet.Active.RemoveAll(p => p.Id == gear.Item.Id);
    }

    private static string SaveText(ArtifactRow row) => $"Спасбросок · {row.Save} · СЛ {row.Difficulty}" +
        (row.Half ? " · при успехе половина урона" : "");

    internal static string Trigger(string formula)
    {
        var amount = SelfEffects.ParseAmount(formula,null) ?? throw new ArgumentException("Неверная формула.");
        return $"{formula} → {HeroStats.Roll(amount)}";
    }

    internal static bool Available(CharacterSheet s, Gear g, ArtifactPower p, SheetAutomation auto) =>
        g.Magic is {} m && m.Powers.Contains(p) && s.Gear.Contains(g) && Equipment2014.CanUse(s,m) &&
        (!m.RequiresAttunement || g.Attuned) && (!p.Equipped || Loadout2014.Equipped(g)) &&
        g.ArtifactResults.GetValueOrDefault(p.Id)?.Disabled != true &&
        (p.Mode == ArtifactMode.Charges ? m.MaxCharges > g.Used : !auto.ItemCharges || p.Cost <= (m.MaxCharges ?? 0)-g.Used);

    internal static string Use(CharacterSheet sheet, Gear gear, ArtifactPower p, SheetAutomation auto,
        Func<int,int>? die = null, Action<SelfEffect,Targeting?>? targetCondition = null)
    {
        if (!Available(sheet,gear,p,auto)) throw new ArgumentException("Действие недоступно. Проверьте экипировку, настройку и заряды.");
        die ??= sides => (int)Random.Shared.NextInt64(1,(long)sides+1);
        int cost = p.Mode == ArtifactMode.Charges ? gear.Item.MaxCharges!.Value - gear.Used : p.Cost;
        var lines = new List<string> { $"{gear.Item.Name} · {p.Name}" };
        if (cost > 0) lines.Add(auto.ItemCharges ? $"Расход зарядов · {cost}" : $"Спишите вручную · {cost}");
        if (p.Legendary)
        {
            if (auto.ItemCharges) Spend(gear,cost);
            return string.Join("\n",lines) + "\nПровал заменён успехом.";
        }
        int n = p.Mode switch
        {
            ArtifactMode.Charges => cost, ArtifactMode.Direct => 1,
            _ => die(p.Rows[^1].Through)
        };
        int index = p.Rows.FindIndex(r => n <= r.Through);
        var row = p.Rows[index];
        if (p.Mode == ArtifactMode.Dice) lines.Add($"к{p.Rows[^1].Through} → {n}");
        bool repeat = p.StopOnRepeat && gear.ArtifactResults.GetValueOrDefault(p.Id)?.Index == index;
        var effects = new List<SelfEffect>();
        int rounds = 0;
        if (repeat) lines.Add("Повтор · эффект прекращён. Действие отключено до сброса.");
        else
        {
            if (row.Target.Length > 0 && targetCondition == null) lines.Add((row.Target == "Цель" ? "Цель" : "Цель · " + row.Target) + " · примените вручную");
            if (row.Save.Length > 0) lines.Add(SaveText(row));
            if (row.Text.Length > 0) lines.Add(row.Text);
            var variants = row.Secondary.Split(',',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (variants.Length > 0)
            {
                int k = die(variants.Length);
                lines.Add($"к{variants.Length} → {k} · {variants[k-1]}");
            }
            int Resolve(EffectAmount a)
            {
                long sum = a.Constant;
                for (int i=0;i<a.DiceCount;i++) sum += die(a.DieSides);
                if (a.DiceCount > 0) lines.Add($"{SelfEffects.AmountText(a)} → {sum}");
                return (int)Math.Clamp(sum,int.MinValue,int.MaxValue);
            }
            if (row.Rounds.Length > 0)
            {
                rounds = Resolve(SelfEffects.ParseAmount(row.Rounds,null)!);
                lines.Add($"Раундов · {rounds}");
            }
            SelfEffect ResolveEffect(SelfEffect e)
            {
                if (e.Amount is not {} a) return e;
                long value = (long)Resolve(a) * row.Multiplier;
                if (a.Modifier != null) value += new HeroStats(sheet).Mod(a.Modifier);
                return e with { Amount = new((int)Math.Clamp(value,e.Operation == SelfOperation.Set ? int.MinValue : 0,int.MaxValue)) };
            }
            effects.AddRange(row.Effects.Select(ResolveEffect));
            if (row.Spell is {} spell)
            {
                lines.Add("Заклинание · " + spell.Name);
                if (auto.Effects && spell.Edition != 2024 && spell.TargetConditions != null)
                    effects.AddRange(spell.TargetConditions.Effects.Select(e => e with { Targeting = spell.Targeting }));
                bool manual = spell.Edition == 2024 || row.Target.Length > 0 || !auto.Effects;
                var cast = spell.Edition == 2024 ? spell.At(spell.Level,sheet.Level) :
                    spell.ForCaster(sheet,spell.Level,auto.Effects,row.Target.Length > 0);
                if (cast.Metrics.Length > 0) lines.Add(cast.Metrics);
                if (cast.Roll is {} roll && !(roll.Kind == SpellRollKind.Healing && cast.Effects.Any(e => e.Parameter == SelfParameter.Healing)))
                    lines.Add($"{roll.Label()} → {roll.Roll().Total}");
                var resolved = cast.Effects.Select(ResolveEffect).ToList();
                if (manual)
                {
                    if (targetCondition != null && auto.Effects && spell.Edition != 2024)
                    {
                        effects.AddRange(resolved.Where(CombatConditions.IsCondition));
                        resolved.RemoveAll(CombatConditions.IsCondition);
                    }
                    if (spell.Edition == 2024) lines.Add("Редакция 2024 · примените вручную");
                    if (resolved.Count > 0) lines.Add(SelfEffects.Describe(resolved,"Примените вручную",true));
                }
                else if (cast.Effects.Count > 0 || spell.Concentration || spell.BookId > 0)
                {
                    var applied = SpellBook2014.Apply(sheet,spell,cast with { Effects = resolved });
                    if (applied.Count > 0) lines.Add(SelfEffects.Describe(applied,"Применено"));
                }
            }
        }
        if (auto.ItemCharges) Spend(gear,cost);
        End(sheet,gear,p.Id);
        var result = new ArtifactResult(index,"",rounds,repeat);
        if (effects.Count > 0)
        {
            foreach (var group in effects.GroupBy(e => e.OnTarget ?? row.Target.Length > 0))
            {
                if (group.Key && auto.Effects && targetCondition != null)
                {
                    foreach (var condition in group.Where(CombatConditions.IsCondition))
                        targetCondition(condition,condition.Targeting ?? row.Targeting);
                    var other = group.Where(e => !CombatConditions.IsCondition(e)).ToList();
                    if (other.Count > 0) lines.Add(SelfEffects.Describe(other,"Цель · примените вручную",true));
                    continue;
                }
                bool apply = !group.Key && auto.Effects;
                if (apply) new HeroStats(sheet).Activate(result.EffectId,gear.Item.Name + " · " + p.Name,false,group);
                var heading = group.Key ? "Цель · примените вручную" : apply ? "Применено" : "На себя · примените вручную";
                lines.Add(SelfEffects.Describe(group,heading,group.Key));
            }
            if (row.Half && effects.Any(e=>e.Parameter==SelfParameter.Damage))
                lines.Add($"Урон при успехе · {effects.Where(e=>e.Parameter==SelfParameter.Damage).Sum(e=>(long)e.Amount!.Constant)/2}");
        }
        var report = string.Join("\n",lines);
        gear.ArtifactResults[p.Id] = result with { Report=report };
        return report;
    }
}
