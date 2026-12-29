namespace DndEncounters;

internal enum FeatEffect { Reference, Roll, Heal, Stabilize, Inspire, Temporary, Self, Spell, Chaos, Check, Portal, ExtraHealing }

internal sealed record FeatResult(string Report, bool ActorChanged, bool TargetChanged);

internal sealed record FeatAction(string Title, FeatEffect Effect = FeatEffect.Roll,
    int Sides = 0, int Dice = 1, int Bonus = 0, ResourcePool? Pool = null, string? Timing = null,
    string? HitDie = null, int Slot = 0, bool Pact = false)
{
    internal bool Kit => Effect is FeatEffect.Heal or FeatEffect.Stabilize;
    internal bool Targeted => Kit || Effect is FeatEffect.Inspire or FeatEffect.Temporary or FeatEffect.ExtraHealing;
    internal string? TargetLimit => Kit ? "Лекарь · получено лечение" :
        Effect == FeatEffect.Inspire ? "Воодушевляющий лидер · получены временные хиты" : null;

    internal static bool IsKit(Gear g) =>
        g.Item.Name.Trim().Equals("Комплект целителя", StringComparison.OrdinalIgnoreCase) ||
        g.Item.Name.Trim().Equals("Набор целителя", StringComparison.OrdinalIgnoreCase);

    internal static int KitMax(Gear g) => g.Item.MaxCharges ?? 10;

    internal string Recharge(CharacterSheet actor, CharacterSheet target)
    {
        if (TargetLimit is { } key)
            return (target.Used.GetValueOrDefault(key) > 0 ? "Уже применено. " : "") +
                "Повторно после короткого или длительного отдыха цели.";
        if (Pool == null) return Timing ?? (Effect == FeatEffect.Reference ?
            "Постоянное или ситуационное правило. Условия указаны в описании." : "Отдельного счётчика нет. Проверьте условия в описании.");
        return $"Осталось {Math.Max(0, Pool.Max - actor.Used.GetValueOrDefault(Pool.Name))} из {Pool.Max} · " +
            (Pool.ShortRest ? "короткий или длительный отдых" : "длительный отдых") +
            (Timing == null ? "" : $" · {Timing}");
    }

    internal string? Blocked(CharacterSheet actor, CharacterSheet target, SheetAutomation auto)
    {
        if (HitDie != null && auto.FeatUses && !actor.Classes.Any(c => c.Name == HitDie && c.Spent < c.Level))
            return "Нет доступных Костей Хитов этого класса.";
        if (Slot > 0 && auto.SpellSlots && (Pact ? actor.UsedPact : actor.UsedSlots)[Slot-1] >= HeroRules2014.Slots(actor, Pact)[Slot-1])
            return "Нет подходящей ячейки.";
        if (auto.FeatUses && Pool != null && actor.Used.GetValueOrDefault(Pool.Name) >= Pool.Max)
            return "Применения закончились.";
        if (auto.FeatUses && TargetLimit is { } key && target.Used.GetValueOrDefault(key) > 0)
            return "Сначала цель должна отдохнуть.";
        if (Kit && auto.ItemCharges && !actor.Gear.Any(g => IsKit(g) && g.Used < KitMax(g)))
            return "Нет комплекта целителя с зарядами. Добавьте его в инвентарь или отключите авторасход зарядов в настройках.";
        if ((Kit || Effect == FeatEffect.ExtraHealing) && target.Failures >= 3) return "Лечение недоступно после трёх провалов спасбросков от смерти.";
        if (Effect == FeatEffect.Stabilize && target.Current != 0) return "Для стабилизации у цели должно быть 0 хитов.";
        return null;
    }

    internal FeatResult Apply(HomebrewFeat feat, CharacterSheet actor, CharacterSheet target, SheetAutomation auto)
    {
        if (Blocked(actor, target, auto) is { } error) throw new ArgumentException(error);
        var lines = new List<string> { Title };
        bool actorChanged = false, targetChanged = false;
        int bonus = Bonus + (Effect == FeatEffect.Heal ? target.Level : 0);
        int total = bonus;
        bool check = Effect is FeatEffect.Check or FeatEffect.Portal;
        if (check && auto.AutomaticSuccess)
            lines.Add("Успех без броска · домашнее правило");
        else if (Sides > 0)
        {
            var dice = Enumerable.Range(0, Dice).Select(_ => Random.Shared.Next(1, Sides + 1)).ToArray();
            total += check ? dice.Max() : dice.Sum();
            lines.Add($"{Dice}к{Sides} · выпало {string.Join(", ", dice)}" +
                (check && Dice > 1 ? $" → {dice.Max()}" : "") +
                (Effect == FeatEffect.Heal ? $" + 4 + {target.Level}" : bonus == 0 ? "" : $" {bonus:+0;-0}") + $" = {total}");
        }
        else if (bonus != 0) lines.Add($"Значение · {total}");
        if (Effect == FeatEffect.Portal)
        {
            if (auto.AutomaticSuccess || auto.CheckResults && total >= 20)
                lines.Add("Успех · откройте или закройте портал на 1 час.");
            else if (!auto.CheckResults) lines.Add("Сравните со СЛ 20. При провале бросьте 3к8 урона силовым полем.");
            else
            {
                var dice = Enumerable.Range(0, 3).Select(_ => Random.Shared.Next(1, 9)).ToArray();
                lines.Add($"Провал · урон силовым полем 3к8 · выпало {string.Join(", ", dice)} = {dice.Sum()}");
                if (auto.Effects)
                {
                    var stats = new HeroStats(actor);
                    actor.Current ??= stats.Maximum;
                    stats.ChangeHealth(dice.Sum(), true, DamageType.Force);
                    actorChanged = true;
                    lines.Add($"Осталось хитов · {actor.Current}, временных · {actor.Temporary}");
                }
                else lines.Add("Учтите урон вручную.");
            }
        }
        if (Effect == FeatEffect.Spell) lines.Add("Ячейка не потрачена. Примените эффект заклинания по описанию.");
        if (Slot > 0)
        {
            if (auto.SpellSlots)
            {
                (Pact ? actor.UsedPact : actor.UsedSlots)[Slot-1]++;
                actorChanged = true;
            }
            lines.Add(auto.SpellSlots ? $"Потрачена ячейка {Slot}-го круга." : "Отметьте ячейку вручную.");
        }
        if (HitDie != null)
        {
            if (auto.FeatUses)
            {
                actor.Classes.First(c => c.Name == HitDie).Spent++;
                actorChanged = true;
            }
            lines.Add(auto.FeatUses ? "Потрачена одна Кость Хитов." : "Отметьте Кость Хитов вручную.");
            if (auto.Effects && Effect == FeatEffect.Self)
            {
                var stats = new HeroStats(actor);
                actor.Current ??= stats.Maximum;
                stats.ChangeHealth(Math.Max(1, total), false);
                actorChanged = true;
                lines.Add($"Хиты после лечения · {actor.Current}");
            }
        }
        if (Effect == FeatEffect.Chaos)
        {
            var rows = OriginCatalog.Books.Blocks(feat).FirstOrDefault(b => b.Rows != null)?.Rows;
            if (rows != null && total < rows.Length) lines.Add(string.Join(" ", rows[total].Skip(1)));
        }
        if (Effect == FeatEffect.Self && feat.Roll is { } roll)
        {
            var result = roll.Roll();
            lines.Add($"{roll.Label()} · выпало {string.Join(", ", result.Dice)} · итог {result.Total}");
        }
        if (Effect == FeatEffect.Self && feat.SelfCast is { } cast)
        {
            var rolled = new HeroStats(actor).Activate(feat.Id, feat.Name, false, cast.Effects, auto.Effects, lines);
            actorChanged |= auto.Effects;
            lines.Add(SelfEffects.Describe(rolled, auto.Effects ? "Эффекты применены" : "Примените вручную"));
        }
        if (Targeted)
        {
            if (auto.Effects)
            {
                targetChanged = true;
                if (Kit || Effect == FeatEffect.ExtraHealing)
                {
                    var stats = new HeroStats(target);
                    int before = target.Current ?? stats.Maximum;
                    target.Current ??= before;
                    stats.ChangeHealth(Math.Max(0, total), false);
                    lines.Add($"Хиты · {before} → {target.Current} из {stats.Maximum}");
                }
                else
                {
                    int before = target.Temporary;
                    target.Temporary = Math.Max(before, total);
                    lines.Add($"Временные хиты · {before} → {target.Temporary}");
                }
            }
            else lines.Add("Хиты не изменены. Внесите результат вручную.");
        }
        if (Kit && auto.ItemCharges)
        {
            var kit = actor.Gear.First(g => IsKit(g) && g.Used < KitMax(g));
            kit.Used++;
            actorChanged = true;
            lines.Add($"Комплект целителя · осталось {KitMax(kit) - kit.Used} применений.");
            if (kit.Used == KitMax(kit) && kit.Quantity > 1) { kit.Quantity--; kit.Used = 0; lines.Add("Открыт следующий комплект."); }
        }
        else if (Kit) lines.Add("Отметьте расход комплекта вручную.");
        if (auto.FeatUses)
        {
            if (Pool != null)
            {
                actor.Used[Pool.Name] = actor.Used.GetValueOrDefault(Pool.Name) + 1;
                actorChanged = true;
            }
            if (TargetLimit is { } key)
            {
                target.Used[key] = 1;
                targetChanged = true;
            }
        }
        else if (Pool != null || TargetLimit != null) lines.Add("Расход применений отмечается вручную.");
        lines.Add(Recharge(actor, target));
        return new(string.Join("\n", lines), actorChanged, targetChanged);
    }
}

internal static class FeatActions2014
{
    private static string Code(HomebrewFeat feat) => feat.Edition == 2014 && feat.Url != null
        ? feat.Url.TrimEnd('/').Split('/').Last().Split('-', 2).Last() : "";

    internal static string? InitiativePool(CharacterSheet sheet) =>
        sheet.Feats.FirstOrDefault(x => Code(x) == "second-chance")?.Name;

    internal static IEnumerable<ResourcePool> ExtraPools(HomebrewFeat feat, int mastery)
    {
        switch (Code(feat))
        {
            case "second-chance": yield return new(feat.Name, 1, true); break;
            case "planar-wanderer": yield return new("Чувство порталов · обнаружен портал", 1, false); break;
            case "gift-of-chromatic-dragon":
                yield return new("Цветная инфузия", 1, false);
                yield return new("Мгновенное сопротивление", mastery, false);
                break;
            case "outlands-envoy":
                yield return new(feat.Name + " · Туманный шаг", 1, false);
                yield return new(feat.Name + " · Языки", 1, false);
                break;
            case "rune-shaper": yield return new(feat.Name + " · Понимание языков", 1, false); break;
        }
    }

    internal static IEnumerable<FeatAction> Actions(HomebrewFeat feat, CharacterSheet sheet, HeroStats stats)
    {
        string code = Code(feat);
        int pb = stats.Mastery;
        var rule = feat.Rules;
        int max = rule?.UsesMastery == true ? pb : rule?.Uses ?? 0;
        ResourcePool? pool = max > 0 ? new(rule!.Resource ?? feat.Name, max, rule.ShortRest) : null;
        bool magic = false;
        foreach (var spell in rule?.Spells ?? [])
        {
            if (spell.Level > sheet.Level) continue;
            magic = true;
            yield return new(spell.Name + " · без ячейки", FeatEffect.Spell,
                Pool: spell.Unlimited ? null : new(feat.Name + " · " + spell.Name, 1, rule!.ShortRest),
                Timing: spell.Unlimited ? "Без ограничения применений" : null);
        }
        foreach (var extra in ExtraPools(feat, pb))
        {
            magic = true;
            if (code == "second-chance")
                yield return new("Противник перебрасывает атаку", Pool: extra, Timing: "также при броске инициативы в начале боя");
            else yield return new(extra.Name, Pool: extra);
        }

        FeatAction Roll(string title, int sides, int count = 1, int bonus = 0) =>
            new(title, Sides: sides, Dice: count, Bonus: bonus, Pool: pool);
        string? SelectedAbility()
        {
            var option = rule?.Options(sheet, feat).FirstOrDefault(x => x.Bonus > 0);
            if (option == null) return null;
            var selected = sheet.Get(option.Key);
            return option.Values.Contains(selected) && stats.Abilities.ContainsKey(selected) ? selected : null;
        }
        switch (code)
        {
            case "actor":
                foreach (string skill in new[] { "Выступление", "Обман" })
                    yield return new($"Выдать себя за другого · {skill} с преимуществом", FeatEffect.Check, 20, 2, stats.SkillBonus(skill));
                break;
            case "dungeon-delver":
                foreach (string skill in new[] { "Восприятие", "Анализ" })
                    yield return new($"Поиск потайных дверей · {skill} с преимуществом", FeatEffect.Check, 20, 2, stats.SkillBonus(skill));
                foreach (string stat in MonsterRules.AbilityNames)
                    yield return new($"Спасбросок против ловушки · {stat} с преимуществом", FeatEffect.Check, 20, 2, stats.Saving(stat));
                break;
            case "planar-wanderer":
                yield return new("Взлом портала · Магия, СЛ 20", FeatEffect.Portal, 20, Bonus: stats.SkillBonus("Магия"),
                    Timing: "После провала на этом портале нужен длительный отдых. Отслеживайте конкретный портал вручную.");
                break;
            case "gift-of-chromatic-dragon":
                yield return new("Дополнительный урон при попадании во время инфузии", Sides: 4, Timing: "Инфузия длится 1 минуту.");
                break;
            case "revenant-blade":
                yield return Roll("Двойной скимитар · основная атака, добавьте модификатор", 4, 2);
                yield return Roll("Двойной скимитар · бонусная атака, добавьте модификатор", 4);
                break;
            case "dwarven-fortitude":
            case "adept-of-the-black-robes":
                bool heal = code == "dwarven-fortitude";
                foreach (var c in sheet.Classes)
                    yield return new($"{c.Name} · к{c.Die} · " + (heal ? "лечение при Уклонении" : "одна кость дополнительного урона"),
                        heal ? FeatEffect.Self : FeatEffect.Roll, c.Die, Bonus: heal ? stats.Mod("Телосложение") : 0,
                        HitDie: c.Name, Timing: "Кости Хитов восстанавливаются во время длительного отдыха.");
                if (sheet.Classes.Count == 0) yield return new("Добавьте класс для выбора Кости Хитов.", FeatEffect.Reference);
                break;
            case "adept-of-the-white-robes":
                bool found = false;
                foreach (bool pact in new[] { false, true })
                {
                    var slots = HeroRules2014.Slots(sheet, pact);
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] <= 0) continue;
                        foreach (var casting in sheet.Classes.Select(c => c.Casting).Where(a => !string.IsNullOrEmpty(a)).Distinct())
                        {
                            found = true;
                            yield return new($"Снижение урона · {(pact ? "договор" : "ячейка")} {i+1} · {casting}",
                                Sides: 6, Dice: i+1, Bonus: stats.Mod(casting), Slot: i+1, Pact: pact,
                                Timing: "Используется ячейка заклинания.");
                        }
                    }
                }
                if (!found) yield return new("Нужны ячейки и базовая характеристика заклинаний.", FeatEffect.Reference);
                break;
            case "dragon-fear":
                yield return new($"Рёв вместо дыхания · спасбросок Мудрости СЛ {8+pb+stats.Mod("Харизма")}",
                    Timing: "Отметьте расход дыхания вручную.");
                break;
            case "telekinetic":
                yield return SelectedAbility() is { } chosen
                    ? new($"Толчок на 5 футов · спасбросок Силы СЛ {8+pb+stats.Mod(chosen)}")
                    : new("Выберите характеристику на шаге «Владения».", FeatEffect.Reference);
                break;
            case "vigor-of-the-hill-giant":
                yield return new("Железный желудок · дополнительное лечение после расхода Костей Хитов", FeatEffect.ExtraHealing, Bonus: stats.Mod("Телосложение")+pb);
                break;
            case "bountiful-luck": yield return new("Союзник повторяет к20", Sides: 20, Timing: "Удача недоступна до конца вашего следующего хода."); break;
            case "elven-accuracy": yield return Roll("Перебросить одну кость атаки с преимуществом", 20); break;
            case "shield-master": yield return new("Толчок щитом · Атлетика", FeatEffect.Check, 20, Bonus: stats.SkillBonus("Атлетика")); break;
            case "grappler": yield return new("Проверка Атлетики для захвата", FeatEffect.Check, 20, Bonus: stats.SkillBonus("Атлетика")); break;
            case "heavy-armor-master": yield return new("Уменьшение подходящего урона в тяжёлом доспехе", Bonus: 3); break;
            case "charger": yield return new("Бонус урона при выполнении условий натиска", Bonus: 5); break;
            case "healer":
                yield return new("Лечение · 1к6 + 4 + Кости Хитов цели", FeatEffect.Heal, 6, Bonus: 4);
                yield return new("Стабилизация · восстановить 1 хит", FeatEffect.Stabilize, Bonus: 1);
                break;
            case "inspiring-leader":
                yield return new("Временные хиты · выберите одного из участников речи", FeatEffect.Inspire,
                    Bonus: sheet.Level + stats.Mod("Харизма"));
                break;
            case "chef":
                yield return new("Порция · временные хиты", FeatEffect.Temporary, Bonus: pb, Timing: "Учтите съеденную порцию вручную.");
                yield return new("Дополнительное лечение во время короткого отдыха", FeatEffect.ExtraHealing, 8);
                break;
            case "knight-of-the-rose":
                if (SelectedAbility() is { } ability)
                    yield return new("Временные хиты · " + ability, FeatEffect.Temporary, 8, Bonus: pb + stats.Mod(ability), Pool: pool);
                else yield return new("Выберите характеристику черты на шаге «Владения».", FeatEffect.Reference);
                break;
            case "lucky": yield return Roll("Дополнительный к20 · выберите результат по правилам черты", 20); break;
            case "martial-adept": yield return Roll("Кость превосходства", 6); break;
            case "poisoner": yield return Roll("Урон ядом при провале спасброска", 8, 2); break;
            case "gift-of-gem-dragon": yield return Roll("Урон силовым полем · при успехе половина", 8, 2); break;
            case "fury-of-the-frost-giant": yield return Roll("Урон холодом при провале", 8, bonus: pb); break;
            case "embar-of-the-fire-giant": yield return Roll("Урон огнём · при успехе половина", 8, bonus: pb); break;
            case "keenness-of-the-stone-giant": yield return Roll("Урон при попадании камнем", 10); break;
            case "agent-of-order": yield return Roll("Дополнительный урон силовым полем", 8); break;
            case "baleful-scion": yield return Roll("Некротический урон · восстановите фактически нанесённый урон", 6, bonus: pb); break;
            case "righteous-heritor": yield return Roll("Уменьшение урона", 10, bonus: pb); break;
            case "cohort-of-chaos": yield return new("Вспышка", FeatEffect.Chaos, 4); break;
            case "squire-of-solamnia":
            case "knight-of-the-crown": yield return Roll("Дополнительный урон при попадании", 8); break;
            case "strike-of-the-giants":
                foreach (var name in new[] { "Холмовой", "Каменный", "Ледяной", "Огненный", "Облачный", "Штормовой" })
                    yield return Roll(name + " удар", name == "Огненный" ? 10 : name == "Облачный" ? 4 : 6);
                break;
            case "defensive-duelist": yield return new("Бонус КД против одной атаки", Bonus: pb); break;
            case "gift-of-metallic-dragon": yield return new("Защитные крылья · бонус КД против атаки", Bonus: pb, Pool: pool); break;
            case "tavern-brawler":
            case "dragon-hide":
            case "polearm-master": yield return Roll("Кость урона · прибавьте модификатор атаки", 4); break;
            case "flames-of-phlegethos": yield return Roll("Огненный урон от пламени", 4); break;
            case "orcish-fury":
            case "piercer":
            case "savage-attacker":
                foreach (int side in new[] { 4, 6, 8, 10, 12 }) yield return Roll($"Кость оружия · к{side}", side);
                break;
            case "adept-of-the-red-robes": yield return new("Магический баланс · заменить результат к20 на 10", Pool: pool); break;
            case "soul-of-the-storm-giant": yield return new("Аура водоворота", Pool: pool); break;
            case "guile-of-the-cloud-giant": yield return new("Облачный побег", Pool: pool); break;
            case "knight-of-the-sword": yield return new("Деморализующий удар", Pool: pool); break;
            case "metamagic-adept": yield return new("Потратить 1 единицу на метамагию", Pool: pool); break;
            default:
                if (feat.SelfCast != null || feat.Roll != null) yield return new("Применить черту", FeatEffect.Self, Pool: pool);
                else if (pool != null) yield return new("Использовать · " + feat.Name, Pool: pool);
                else if (!magic) yield return new("Условия и действие черты", FeatEffect.Reference);
                break;
        }
    }
}
