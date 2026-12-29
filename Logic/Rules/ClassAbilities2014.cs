namespace DndEncounters;

internal static class ClassAbilities2014
{
    internal static int Level(CharacterSheet sheet,string name) =>
        sheet.Classes.FirstOrDefault(c => c.Custom == null && (c.Name == name || c.Subclass == name))?.Level ?? 0;

    internal static bool Invocation(CharacterSheet s,string name)
    {
        var warlock = s.Classes.Find(c => c.Custom == null && c.Name == "Колдун" && c.Level >= 2);
        if (warlock?.Article is not {} article) return false;
        int count = int.Parse(article.ResourceColumns[0].Values[warlock.Level-1]);
        return Enumerable.Range(0,count).Any(i => string.Equals(s.Get($"Умения/Колдун/Таинственные воззвания/{i}"),
            name,StringComparison.OrdinalIgnoreCase));
    }

    private static DamageType? Dragon(CharacterSheet s) => s.Get("Умения/Чародей/Драконий предок/0") switch
    {
        "Белый" or "Серебряный" => DamageType.Cold,
        "Синий" or "Бронзовый" => DamageType.Lightning,
        "Красный" or "Золотой" or "Латунный" => DamageType.Fire,
        "Медный" or "Чёрный" => DamageType.Acid,
        "Зелёный" => DamageType.Poison,
        _ => null
    };

    internal static int SpellBonus(CharacterSheet s,HomebrewSpell spell,DamageType? type)
    {
        int charisma = 0;
        if (type is DamageType.Radiant or DamageType.Fire && Level(s,"Небожитель") >= 6) charisma++;
        if (type != null && Level(s,"Наследие драконьей крови") >= 6 && Dragon(s) == type) charisma++;
        if (spell.Level == 0 && spell.Name.Equals("Мистический заряд",StringComparison.OrdinalIgnoreCase) &&
            Invocation(s,"Мучительный взрыв")) charisma++;
        bool evocation = spell.School == "Воплощение" && Level(s,"Школа Воплощения") >= 10 &&
            SpellRules2014.Owner(s,spell)?.Name == "Волшебник";
        bool potent = spell.Level == 0 && s.Classes.Any(c => c.Name=="Жрец" && c.Level>=8 && c.Custom == null &&
            c.Subclass is "Домен знаний" or "Домен света" or "Домен упокоения" or "Домен магии" or "Домен мира") &&
            SpellRules2014.Owner(s,spell)?.Name == "Жрец";
        if (!evocation && !potent && charisma == 0) return 0;
        var stats = new HeroStats(s);
        return (evocation ? stats.Mod("Интеллект") : 0) + (potent ? stats.Mod("Мудрость") : 0) + charisma * stats.Mod("Харизма");
    }

    internal const string Ward = "Магическая защита";
    internal static int WardLimit(CharacterSheet s,HeroStats stats) =>
        Level(s,"Школа Ограждения") is >= 2 and var level ? Math.Max(0,level*2+stats.Mod("Интеллект")) : 0;

    internal static void Abjure(CharacterSheet s,HeroStats stats,string school,int rank)
    {
        if (rank == 0 || school != "Ограждение" || WardLimit(s,stats) is not (> 0 and var maximum)) return;
        int value = s.Fields.ContainsKey(Ward) ? Math.Min(maximum,s.Number(Ward)+2*rank) : maximum;
        s.Fields[Ward] = value.ToString();
    }

    internal static Dictionary<string,int> OnInitiative(CharacterSheet s)
    {
        var restored = new Dictionary<string,int>();
        foreach (var pool in HeroRules2014.Pools(s,new HeroStats(s)))
        {
            if (s.Used.GetValueOrDefault(pool.Name) < pool.Max) continue;
            int amount = pool.Name switch
            {
                "Ци" when Level(s,"Монах") >= 20 => 4,
                "Вдохновение барда" when Level(s,"Бард") >= 20 => 1,
                "Боевой дух" when Level(s,"Самурай") >= 10 => 1,
                "Боевое превосходство" when Level(s,"Мастер боевых искусств") >= 15 => 1,
                "Магический выстрел" when Level(s,"Мистический лучник") >= 15 => 1,
                _ => 0
            };
            if (amount > 0) restored[pool.Name] = amount;
        }
        return restored;
    }

    internal static int RestTempHp(CharacterSheet s,HeroStats stats) =>
        Level(s,"Небожитель") is >= 10 and var n ? Math.Max(0,n+stats.Mod("Харизма")) : 0;

    internal static IEnumerable<ClassFeature> SubclassAt(HeroClass c,int level)
    {
        if (c.Official is not {} sub || !sub.Features.TryGetValue(level,out var names)) yield break;
        foreach (var name in names.Split(" · "))
        {
            int start = Array.FindIndex(sub.Blocks,b => b.Text.Equals(name,StringComparison.OrdinalIgnoreCase));
            if (start < 0) { yield return new(name,sub.Name); continue; }
            var parts = sub.Blocks.Skip(start+1).TakeWhile(b => b.Heading == 0 || b.Heading > sub.Blocks[start].Heading)
                .Select(b => b.Rows is {Length:>0} rows ? TextTable.Format(rows.ToList()) : b.Text);
            yield return new(name,string.Join("\n",parts));
        }
    }

    internal static IEnumerable<(int Level,ClassFeature Feature)> Known(HeroClass c)
    {
        for (int level=1;level<=c.Level;level++)
        {
            if (c.Article is {} a)
            {
                foreach (var f in a.AtLevel(level))
                    if (f != a.Upgrade && f != a.Choice) yield return (level,f);
                foreach (var f in SubclassAt(c,level)) yield return (level,f);
            }
            else foreach (var l in new[] { c.Custom!.Levels[level-1], c.Specialization?.Levels[level-1] })
                if (l?.HasContent == true) yield return (level,new(l.Features,l.Description + "\n" + l.Resources));
        }
    }

    internal static string Label(string name) => name.Length > 0 && name.ToUpperInvariant() == name
        ? name[..1] + name[1..].ToLowerInvariant() : name;

    // Ресурс создаётся только для открытого умения. Восстановление общее с остальными запасами листа.
    internal static IEnumerable<ResourcePool> Pools(CharacterSheet s,HeroStats stats)
    {
        if (Progression2014.Style(s,Progression2014.Technique)) yield return new(Progression2014.Technique,1,true);
        int Mod(string ability) => Math.Max(1,stats.Mod(ability));
        foreach (var c in s.Classes.Where(c => c.Custom == null))
        {
            int n = c.Level;
            if (c.Name == "Плут" && n >= 20) yield return new("Удача",1,true);
            if (c.Name == "Изобретатель" && n >= 7) yield return new("Проблеск гениальности",Mod("Интеллект"),false);
            if (c.Name == "Паладин" && n >= 14) yield return new("Очищающее касание",Mod("Харизма"),false);
            if (c.Name == "Колдун" && n >= 20) yield return new("Мистический мастер",1,false);
            if (c.Official is not {} sub) continue;
            if (sub.Name == "Лунное чародейство")
                foreach (var phase in Metamagic2014.Phases.Where(p => n >= 6 || p == Metamagic2014.Phase(s)))
                    yield return new("Лунное воплощение · "+phase,1,false);
            if (sub.Name == "Рунный рыцарь" && n >= 3)
                foreach (var rune in Progression2014.Groups(c).Single(g => g.Title=="Резчик рун").Chosen(s,c))
                    yield return new(rune.Name,n >= 15 ? 2 : 1,true);
            foreach (var key in sub.Features.Where(x => x.Key <= n).SelectMany(x => x.Value.Split(" · ")).Select(Label).Distinct())
            {
                (int count,bool shortRest) = key switch
                {
                    "Гнев бури" or "Боевой священник" or "Защищающая вспышка" or "Глаза могилы" or
                    "Страж на пороге смерти" or "Воплощение закона" or "Скрытые пути" or "Грибковая инфекция" or
                    "Туманный странник" or "Безошибочный взгляд" => (Mod("Мудрость"),false),
                    "Охотничьи чувства" => (Mod("Мудрость"),true),
                    "Восстанавливающие реагенты" or "Магическая встряска" or "Кратковременный стазис" or
                    "Агрессивное притяжение" => (Mod("Интеллект"),false),
                    "Заразительное вдохновение" or "Блестящая оборона" => (Mod("Харизма"),false),
                    "Раскрыть потенциал" or "Поглотить потенциал" or "Защитный маневр" => (Mod("Телосложение"),false),
                    "Непоколебимая метка" => (Mod("Сила"),false),
                    "Магическая осведомлённость" or "Поддерживающая магия" or "Заразная ярость" or "Зов охоты" or
                    "Ободряющая связь" or "Шаги ночи" or "Прижигающее пламя" or "Космическое знамение" or
                    "Мощь великана" or "Рунический щит" or "Дыхание дракона" or "Расправленные крылья" or
                    "Извивающаяся волна" or "Растворение в рое" or "Могильные вопли" or "Восстановление баланса" or
                    "Звёздная карта" or "Превосходная связь" or "Лунные Дары" or "Щупальце из глубин" or "Стихийный дар" or "Ужасающий облик" or
                    "Песнь клинка" or "Пробуждение разума" => (stats.Mastery,false),
                    "Боевое превосходство" => (n >= 15 ? 6 : n >= 7 ? 5 : 4,true),
                    "Псионическая сила" => (2 * stats.Mastery,false),
                    "Знамение" => (n >= 14 ? 3 : 2,false),
                    "Лечащий свет" => (n+1,false),
                    "Утешение летнего двора" => (n,false),
                    "Боевой дух" => (3,false),
                    "Магический выстрел" => (2,true),
                    "Хроно-сдвиг" => (2,false),
                    "Душа ветра" or "Мастер телекинеза" or "Обнаружить портал" or "Перевёртыш" or
                    "Совет предков" or "Завораживающее выступление" or "Несокрушимое величие" or "Слова ужаса" or
                    "Мантия шёпотов" or "Знание тени" or "Видения прошлого" or "Тотем духов" or "Странник во снах" or
                    "Эхо-мученик" or "Эфирный шаг" or "Враг заклинателя" or "Мастер дуэлянт" or "Любимчик богов" or
                    "Фейское присутствие" or "Туманное исчезновение" or "Тёмное исступление" or "Удача темнейшего" or
                    "Энтропическая опека" or "Нерушимая жизнь" or "Проклятие ведьмовского клинка" or
                    "Бездонное погружение" or "Собственная иллюзорность" or "Третий глаз" or "Сжатие магии" => (1,true),
                    "Сосуд гения" or "Единство со словом" or "Аспект вирма" or "Глаза ночи" or
                    "Мистическая пушка" or "Фанатичное присутствие" or "Мантия величия" or "Универсальная речь" or
                    "Благословление кузницы" or "Верные призванные" or "Огненное возрождение" or "Стойкость перед смертью" or
                    "Исцеление тела" or "Рука абсолютного милосердия" or "Святой нимб" or "Бессмертный страж" or
                    "Древний чемпион" or "Мстящий ангел" or "Жуткий лорд" or "Возвышенный чемпион" or
                    "Непобедимый покоритель" or "Живая легенда" or "Оплот смертных" or "Вор заклинаний" or
                    "Подкрепление фей" or "Дрейк-компаньон" or "Дыхание дрейка" or "Призрачная походка" or
                    "Психическая завеса" or "Раздирание разума" or "Неземное восстановление" or "Сила могилы" or
                    "Искажающий взрыв" or "Медитация порядка" or "Заводная кавалькада" or "Бросок сквозь ад" or
                    "Отринув смерть" or "Проклятый спектр" or "Жгучее возмездие" or "Опутывающие щупальца" or
                    "Духовная проекция" or "Безопасное перемещение" or "Гений преобразования" or "Горизонт событий" or
                    "Мастер скриптория" or "Созидательное выступление" or "Оживляющее выступление" => (1,false),
                    _ => (0,false)
                };
                if (count > 0) yield return new(key,count,shortRest);
            }
        }
    }

    internal static IEnumerable<SelfEffect> Defenses(CharacterSheet s)
    {
        static SelfEffect Resist(params DamageType[] types) => new() { Parameter = SelfParameter.Resistance, DamageTypes = types };
        static SelfEffect Immune(params DamageType[] types) => new() { Parameter = SelfParameter.Immunity, DamageTypes = types };
        static SelfEffect Condition(params string[] names) => new() { Parameter = SelfParameter.ConditionImmunity, Conditions = names };
        if (Level(s,"Монах") >= 10 || Level(s,"Круг земли") >= 10 || Level(s,"Алхимик") >= 15)
        {
            yield return Immune(DamageType.Poison);
            yield return Condition("Отравление");
        }
        if (Level(s,"Алхимик") >= 15) yield return Resist(DamageType.Acid);
        if (Level(s,"Паладин") >= 10 && s.Current != 0) yield return Condition("Испуг");
        if (Level(s,"Клятва преданности") >= 7 && s.Current != 0 || Level(s,"Архифея") >= 10) yield return Condition("Очарование");
        if (Level(s,"Домен кузни") >= 17) yield return Immune(DamageType.Fire);
        else if (Level(s,"Домен кузни") >= 6) yield return Resist(DamageType.Fire);
        if (Level(s,"Штормовое колдовство") >= 18) yield return Immune(DamageType.Lightning,DamageType.Thunder);
        else if (Level(s,"Штормовое колдовство") >= 6) yield return Resist(DamageType.Lightning,DamageType.Thunder);
        if (Level(s,"Аберрантный разум") >= 6 || Level(s,"Пси-воин") >= 10) yield return Resist(DamageType.Psychic);
        if (Level(s,"Школа Некромантии") >= 10 || Level(s,"Нежить") >= 10) yield return Resist(DamageType.Necrotic);
        if (Level(s,"Гений") >= 6 && (s.Get("Умения/Колдун/Вид гения/0") switch
            {
                "Дао" => DamageType.Bludgeoning,"Джинн" => DamageType.Thunder,
                "Ифрит" => DamageType.Fire,"Марид" => DamageType.Cold,_ => (DamageType?)null
            }) is {} genie) yield return Resist(genie);
        if (Level(s,"Путь буревестника") >= 6 && (s.Get("Умения/Варвар/Аура бури/0") switch
            {
                "Пустыня" => DamageType.Fire, "Море" => DamageType.Lightning, "Тундра" => DamageType.Cold,_ => (DamageType?)null
            }) is {} storm) yield return Resist(storm);
        if (Level(s,"Небожитель") >= 6) yield return Resist(DamageType.Radiant);
        if (Level(s,"Бездонный") >= 6) yield return Resist(DamageType.Cold);
        if (Level(s,"Круг спор") >= 14) yield return Condition("Ослепление","Глухота","Испуг","Отравление");
    }
}
