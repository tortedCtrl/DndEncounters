using static DndEncounters.SelfParameter;

namespace DndEncounters;

// Пользовательские примеры. Каждый вызов создаёт независимые действия и предметы.
internal static class ArtifactExamples
{
    internal static readonly HomebrewSpell Agathys = new()
    {
        Id = Guid.Parse("a9deee9b-0c1e-4e31-b818-fb5c01608508"),
        Name = "Доспех Агатиса", School = "Ограждение", Level = 1, Source = "Homebrew · Статуэтка",
        CastingTime = "При активации статуэтки", Range = "На себя", Target = SelfCast.TargetName,
        Duration = "По описанию предмета", Description = "Вариант статуэтки. Бросьте 1к4 и примените множитель результата к временным хитам.",
        SelfCast = new(false,[new() { Parameter = TemporaryHitPoints, Amount = new(0,null,1,4) }])
    };

    internal static HomebrewMagicItem[] Create()
    {
        SelfEffect Bonus(SelfParameter key, int n, string? choice = null) => new()
        {
            Parameter = key, Choice = choice, Amount = new(Math.Abs(n)),
            Operation = n < 0 ? SelfOperation.Decrease : SelfOperation.Increase
        };
        SelfEffect Dice(SelfParameter key, int count, int sides, DamageType? type = null) => new()
        {
            Parameter = key, Amount = new(0,null,count,sides), DamageTypes = type is {} t ? [t] : []
        };
        const string allies = "Союзники в 30 фт. в начале хода";
        var ring = new HomebrewMagicItem
        {
            Name = "Кольцо опасности", Category = "Кольцо", Rarity = "Артефакт",
            Description = "Преимущество против эффектов, включая ловушки, засады и заклинания. В первом раунде ходите первым, далее по инициативе.",
            MaxCharges = 1, Recharge = "1 раз в день",
            Effects = new(true, [
                new() { Parameter = SaveAdvantageVsEffect, Choice = "Ловкость", When = ItemTrigger.Worn },
                new() { Parameter = FirstRoundPriority, Choice = "Только в первом раунде", When = ItemTrigger.Worn }
            ]),
            Powers = [new("Легендарное сопротивление",ArtifactMode.LegendaryCheck,[]) { Ability = "Ловкость", Cost = 1, Equipped = true }]
        };
        var pendant = new HomebrewMagicItem
        {
            Name = "Кулон мастерства", Category = "Чудесный предмет", Rarity = "Артефакт", Activation = "Действие",
            Description = "Позолоченный кулон в виде латной перчатки с осколком. Действует сутки, затем отключается на сутки. Повтор результата отключает кулон на сутки. Аура действует в начале хода в пределах 30 футов.",
            Powers = [new("Аура · действие",ArtifactMode.Dice,[
                new(1,"Разделите магический урон на 1,5 с округлением вниз.",[],allies),
                new(2,"Защита",[Bonus(ArmorClass,1)],allies),
                new(3,"Регенерация в начале каждого хода · 1к4.",[],allies,OnTurn:"1к4"),
                new(4,"Скорость +10 футов.",[],allies),
                new(5,"Добавьте одну кость урона оружия.",[Bonus(WeaponDamageDice,1)],allies),
                new(6,"Стихийный плащ. В начале хода существа в 5 футах от носителя — 1к6 урона, при атаке на носителя — 2к6.",[],allies,
                    "Звук, Кислота, Огонь, Психическая энергия, Силовое поле, Холод, Электричество, Яд",OnTurn:"1к6",OnAttack:"2к6"),
                new(7,"+1 к броску попадания.",[Bonus(HitBonus,1)],allies),
                new(8,"Ослабление",[Bonus(ArmorClass,-1)],"Враги в 30 фт. в начале хода"),
                new(9,"Защита от эффектов",[new() { Parameter = SaveAdvantage, Choice = "Все" }],allies),
                new(10,"Добавьте одну кость урона заклинания.",[Bonus(SpellDamageDice,1)],allies)
            ]) { StopOnRepeat = true }]
        };
        var statue = new HomebrewMagicItem
        {
            Name = "Маленькая статуэтка в виде младенца", Category = "Чудесный предмет", Rarity = "Артефакт",
            Description = "Потрескавшийся тёмный воск чуть нагревается в ладонях и пульсирует.",
            MaxCharges = 1, Recharge = "1 раз в день", Activation = "Бонусное действие или реакция",
            Powers = [
                new("Бонусное действие",ArtifactMode.Dice,[
                    new(1,"Защита",[Bonus(ArmorClass,1) with { Amount = new(1,null,1,4) }]),
                    new(2,"Лечение · (уровень − 2)к4 + модификатор базовой характеристики",
                        [],"Ближайший союзник с наименьшим числом хитов"),
                    new(3,"Сопротивление всему урону",[new() { Parameter = Resistance, DamageTypes = Enum.GetValues<DamageType>() }],Rounds:"1к4"),
                    new(4,"",[],Multiplier:5,Spell:Agathys)
                ]) { Cost = 1 },
                new("Реакция",ArtifactMode.Dice,[
                    new(1,"Защита до конца раунда",[Bonus(ArmorClass,5)],Rounds:"1"),
                    new(2,"Адское возмездие",[Dice(Damage,1,10)],"Атакующий")
                ]) { Cost = 1 }
            ]
        };
        string[] areas = ["5 фт.","5 фт.","5 фт.","Конус 10 фт.","Конус 10 фт.","Конус 15 фт.","Конус 15 фт.","Куб 3×3"];
        int[] push = [0,0,0,5,10,15,20,30];
        var rows = new List<ArtifactRow>();
        for (int i=1;i<=8;i++)
        {
            string note = "При успехе прочих эффектов нет.";
            if (i>=4) note += $" Провал — сбит с ног, отбрасывание на {push[i-1]} фт., глухота на {(i<=5?1:i<=7?2:3)} раунд(а).";
            if (i>=6) note += $" Ослепление на {i-5} раунд(а).";
            if (i==8) note += " Ошеломление на 1 раунд.";
            rows.Add(new(i,note,[Dice(Damage,i,6,DamageType.Radiant)],"Все перед героем · " + areas[i-1],
                Save:"Ловкость", Difficulty:10+i, Half:true));
        }
        var shield = new HomebrewMagicItem
        {
            Name = "Щит Миро", Category = "Щит", Rarity = "Артефакт", BaseItem = "Щит",
            Description = "Светлый щит в форме листа с объёмной чеканкой. Промах по владельцу считается ударом по щиту по решению мастера. Попадание и удар щитом сопровождаются громким звуком.",
            Activation = "Вместо одной атаки в свой ход", MaxCharges = 8, ChargeLifetimeSeconds = 18,
            Recharge = "+1 за попадание по щиту. Каждый заряд живёт 18 секунд.",
            Powers = [new("Удар щитом",ArtifactMode.Charges,rows) { Equipped = true }]
        };
        return [ring,pendant,statue,shield];
    }
}
