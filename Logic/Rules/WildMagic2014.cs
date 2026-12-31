namespace DndEncounters;

internal static class WildMagic2014
{
    internal const string MaxDamage = "Дикая магия · максимум урона следующего заклинания";
    private const string Counter = "Дикая магия/Промахи";
    private const string Epoch = "Дикая магия/Сброс";

    internal record Check(int Die, int Threshold, Result[] Results);
    internal record Result(int Roll, string Description, string Formula, int Amount)
    {
        internal int Key => (Roll-1)/2*2+1;
        internal string? Condition => Key switch
        {
            41 => "Недееспособность", 67 => "Испуг", 69 or 89 => "Невидимость",
            73 => "Отравление", 75 => "Ослепление", _ => null
        };
        internal string? Action => Key switch
        {
            7 => $"Получить {Amount} урона огнём",
            65 => $"Получить {Amount} урона электричеством",
            83 => $"Получить {Amount} урона и применить лечение",
            11 or 17 or 23 or 25 or 35 or 55 or 79 or 97 => "Добавить к внешности",
            15 => "Восстановить 5 хитов за один ход",
            39 => $"Восстановить хиты · {Amount}",
            33 or 41 or 51 or 71 or 93 or 95 => "Применить к себе",
            59 => "Вернуть младшую ячейку",
            99 => "Вернуть единицы чародейства",
            _ => Condition == null ? null : "Добавить состояние · " + Condition
        };
    }

    internal static int Threshold(CharacterSheet s, SheetAutomation settings) =>
        settings.RisingWildMagic && s.Get(Epoch) == settings.WildMagicEpoch.ToString()
            ? 1 + Math.Clamp(s.Number(Counter),0,19) : 1;

    internal static Check? Spend(CharacterSheet s, SheetAutomation settings, Func<int,int>? die = null)
    {
        int level = ClassAbilities2014.Level(s,"Дикая магия");
        if (!settings.WildMagic || level < 1) return null;
        die ??= sides => Random.Shared.Next(1,sides+1);
        int threshold = Threshold(s,settings);
        int roll = die(20);
        bool surge = roll <= threshold;
        if (settings.RisingWildMagic)
        {
            s.Fields[Epoch] = settings.WildMagicEpoch.ToString();
            s.Fields[Counter] = surge ? "0" : Math.Min(19,threshold).ToString();
        }
        if (!surge) return new(roll,threshold,[]);
        int first = die(100);
        int second = level >= 14 ? die(100) : 0;
        return new(roll,threshold,second == 0 ? [Resolve(first,die)] : [Resolve(first,die),Resolve(second,die)]);
    }

    internal static Result Resolve(int roll, Func<int,int> die)
    {
        if (roll is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(roll));
        var sub = ClassCatalog.Articles.Single(a=>a.Profile.Name=="Чародей").Subclasses.Single(s=>s.Name=="Дикая магия");
        var table = sub.Blocks.First(b=>b.Rows is {Length:51} rows && rows[0][0]=="к100").Rows!;
        int key = (roll-1)/2*2+1;
        var (count,sides) = key switch
        {
            7 => (8,6), 11 or 35 or 83 => (1,10), 37 => (1,6), 39 => (2,10),
            65 => (4,10), 73 => (1,4), _ => (0,0)
        };
        int amount = count == 0 ? key == 15 ? 5 : 0 : Enumerable.Range(0,count).Sum(_=>die(sides));
        string text = table[(roll+1)/2][1];
        if (key is 11 or 35)
            text += $"\n{(key==11 ? "Рост, дюймы" : "Возраст, годы")} · {(amount%2==0 ? "+" : "−")}{amount}";
        return new(roll,text,count==0 ? "" : $"{count}к{sides} = {amount}",amount);
    }

    internal static void Apply(CharacterSheet s, Result effect, bool half = false, int healing = 0)
    {
        var stats = new HeroStats(s);
        int key = effect.Key;
        if (effect.Action == null) throw new ArgumentException("Эффект разыгрывается вручную.");
        if (effect.Condition is {} condition && !stats.Effects.Any(e=>e.Parameter==SelfParameter.ConditionImmunity && e.Conditions.Contains(condition)))
            CombatConditions.Change(s.Conditions,s.ConditionEnds,condition,false,null);
        void Activate(string title, params SelfEffect[] effects)
        {
            s.Active.RemoveAll(p=>p.Name==title);
            stats.Activate(Guid.NewGuid(),title,false,effects);
        }
        switch (key)
        {
            case 7: stats.ChangeHealth(half ? effect.Amount/2 : effect.Amount,true,DamageType.Fire); break;
            case 65: stats.ChangeHealth(effect.Amount,true,DamageType.Lightning); break;
            case 83:
                stats.ChangeHealth(effect.Amount,true,DamageType.Necrotic);
                if (healing > 0 && !Life2014.Dead(s)) stats.ChangeHealth(healing,false);
                break;
            case 15 or 39: stats.ChangeHealth(effect.Amount,false); break;
            case 33:
                s.Active.RemoveAll(p=>p.Name==MaxDamage);
                s.Active.Add(new(Guid.NewGuid(),MaxDamage,false,[]));
                break;
            case 41: Activate("Горшок с цветами",new SelfEffect {Parameter=SelfParameter.Vulnerability,DamageTypes=Enum.GetValues<DamageType>()}); break;
            case 51: Activate("Призрачный щит · 1 мин",new SelfEffect {Parameter=SelfParameter.ArmorClass,Operation=SelfOperation.Increase,Amount=new(2)}); break;
            case 59:
                for (int i=0;i<9;i++)
                {
                    if (s.UsedSlots[i]>0) { s.UsedSlots[i]--; break; }
                    if (s.UsedPact[i]>0) { s.UsedPact[i]--; break; }
                }
                break;
            case 71: Activate("Сопротивление урону · 1 мин",new SelfEffect {Parameter=SelfParameter.Resistance,DamageTypes=Enum.GetValues<DamageType>()}); break;
            case 93: Activate("Увеличение · 1 мин",new SelfEffect {Parameter=SelfParameter.Size,Choice="На одну категорию больше"}); break;
            case 95: Activate("Уязвимость · 1 мин",new SelfEffect {Parameter=SelfParameter.Vulnerability,DamageTypes=[DamageType.Piercing]}); break;
            case 99: s.Used.Remove(SpellRules2014.Points); break;
            default:
                if (effect.Condition == null)
                    s.Fields["Внешность"] = (s.Get("Внешность").TrimEnd()+"\n"+effect.Description).TrimStart();
                break;
        }
    }
}
