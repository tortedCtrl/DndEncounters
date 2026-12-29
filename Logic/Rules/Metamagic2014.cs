namespace DndEncounters;

internal static class Metamagic2014
{
    internal static IEnumerable<Progression2014.Option> Choices(CharacterSheet s) =>
        s.Classes.Where(c => c.Name == "Чародей" && c.Custom == null).SelectMany(c =>
            Progression2014.Groups(c).Where(g => g.Title == "Метамагия").SelectMany(g => g.Chosen(s,c)));

    internal static readonly string[] Phases = ["Полнолуние","Новолуние","Полумесяц"];
    internal const string Moon = "Фаза луны";
    internal const string Boons = "Лунные Дары";
    internal static string Phase(CharacterSheet s) => Phases.Contains(s.Get(Moon)) ? s.Get(Moon) : Phases[0];
    internal static bool Matches(CharacterSheet s,HomebrewSpell spell) =>
        ClassAbilities2014.Level(s,"Лунное чародейство") >= 6 && (Phase(s) switch
        {
            "Полнолуние" => spell.School is "Ограждение" or "Прорицание",
            "Новолуние" => spell.School is "Очарование" or "Некромантия",
            _ => spell.School is "Иллюзия" or "Преобразование"
        });

    internal static void ChangePhase(CharacterSheet s,string phase,bool spend)
    {
        int n = ClassAbilities2014.Level(s,"Лунное чародейство");
        if (n < 6 || !Phases.Contains(phase) || phase==Phase(s)) throw new ArgumentException("Смена фазы недоступна.");
        int used = s.Used.GetValueOrDefault(SpellRules2014.Points);
        if (spend && used >= n) throw new ArgumentException("Нет единиц чародейства.");
        if (spend) s.Used[SpellRules2014.Points] = used+1;
        s.Fields[Moon] = phase;
    }

    internal static int Cost(string name,int rank) => name switch
    {
        "" => 0, "Удвоенное заклинание" => Math.Max(1,rank),
        "Ускоренное заклинание" or "Ищущее заклинание" => 2,"Непреодолимое заклинание" => 3,_ => 1
    };

    internal static bool Fits(string name,HomebrewSpell sp) => name switch
    {
        "Ускоренное заклинание" => sp.CastingTime == "1 действие",
        "Удвоенное заклинание" => sp.Target != SelfCast.TargetName && !sp.Range.Equals("На себя",StringComparison.OrdinalIgnoreCase),
        "Далёкое заклинание" => !sp.Range.Equals("На себя",StringComparison.OrdinalIgnoreCase),
        "Неуловимое заклинание" => sp.Verbal || sp.Somatic,
        "Усиленное заклинание" => sp.Roll?.Kind == SpellRollKind.Damage,
        "Продлённое заклинание" => sp.Duration.Contains("минут") || sp.Duration.Contains("час"),
        "Преобразованное заклинание" => sp.Roll?.DamageType is {} type && Elements.Contains(type),
        _ => true
    };
    internal static readonly DamageType[] Elements =
        [DamageType.Acid,DamageType.Cold,DamageType.Fire,DamageType.Lightning,DamageType.Poison,DamageType.Thunder];

    internal static int Validate(CharacterSheet s,string name,HomebrewSpell sp,int rank,bool spend,DamageType? element,bool discount = false)
    {
        if (name.Length == 0) return 0;
        if (!Choices(s).Any(o => o.Name == name) || !Fits(name,sp))
            throw new ArgumentException("Метамагия недоступна для этого заклинания.");
        if (discount && (!Matches(s,sp) || spend && s.Used.GetValueOrDefault(Boons) >= new HeroStats(s).Mastery))
            throw new ArgumentException("Лунные дары недоступны.");
        int cost = Cost(name,rank) - (discount ? 1 : 0);
        if (spend && s.Used.GetValueOrDefault(SpellRules2014.Points) + cost > SpellRules2014.Sorcerer(s))
            throw new ArgumentException("Недостаточно единиц чародейства.");
        if (name == "Преобразованное заклинание" && (element == null || !Elements.Contains(element.Value) || element == sp.Roll?.DamageType))
            throw new ArgumentException("Выберите другой тип урона.");
        return spend ? cost : 0;
    }
}
