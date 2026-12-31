using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DndEncounters;

public partial class MainWindow
{
    private StackPanel _fixedCombat = null!;
    private ComboBox _heroTeam = null!, _monsterTeam = null!;
    private Encounter? _sheetBattle;
    private CombatState? _tabState;
    private readonly Dictionary<Guid,int> _sheetTabs = [];
    private readonly List<EncounterMember> _battleTabs = [];
    private readonly HashSet<Guid> _expanded = [];
    private readonly Dictionary<Guid,HashSet<Guid>> _targets = [];
    private enum AttackResult { Miss, Hit, Critical }
    private readonly Dictionary<(Guid,Guid),AttackResult> _hits = [];
    private List<Hero> SheetHeroes => _sheetBattle == null ? _heroes :
        _sheetBattle.ActiveCombat.Heroes.Select(m => m.BattleHero).OfType<Hero>().ToList();

    private static void SyncToSheet(EncounterMember m)
    {
        if (m.BattleHero?.Sheet is not {} s) return;
        s.Current = m.HitPoints;
        s.Temporary = m.TempHitPoints;
        s.Concentrating = m.Concentrating;
    }

    private static void SetBattleHero(EncounterMember m,Hero h)
    {
        m.BattleHero = h;
        m.ImagePath = h.ImagePath;
        m.Name = h.Name;
        m.MaxHitPoints = h.MaxHitPoints;
        m.HitPoints = h.Sheet!.Current ?? h.MaxHitPoints;
        m.TempHitPoints = h.Sheet.Temporary;
        m.Concentrating = h.Sheet.Concentrating;
    }

    private void OpenBattleSheet(Encounter battle,EncounterMember m)
    {
        if (!_battleTabs.Contains(m))
        {
            if (_battleTabs.Count >= 15) { BattleNotice("Открыто 15 листов. Закройте одну вкладку."); return; }
            _battleTabs.Add(m);
        }
        _sheetBattle = battle;
        ShowSheet(m.BattleHero!,_sheetTabs.GetValueOrDefault(m.Id));
    }

    private Control BattleTabs(Encounter battle,EncounterMember? current)
    {
        var row = new WrapPanel { ItemSpacing = 6, IsVisible = _battleTabs.Count > 0 };
        row.Children.Add(ActionButton("Бой", () => ShowCombat(battle),current == null));
        foreach (var m in _battleTabs)
        {
            row.Children.Add(FieldRow("Auto,Auto",ActionButton(m.Name,() => OpenBattleSheet(battle,m),current == m),
                ActionButton("×",() =>
                {
                    _battleTabs.Remove(m);
                    _sheetTabs.Remove(m.Id);
                    if (current == null || m == current) ShowCombat(battle);
                    else OpenBattleSheet(battle,current);
                })));
        }
        return row;
    }

    private Button TeamButton(Encounter battle,EncounterMember m)
    {
        Button button = null!;
        button = ActionButton($"Команда {m.Team}",() =>
        {
            m.Team = m.Team % Math.Max(2,battle.ActiveCombat.TeamCount) + 1;
            button.Content = $"Команда {m.Team}";
            SaveCombat(battle);
            if (_sheetBattle == null) ShowCombat(battle);
        });
        return button;
    }

    private void UseTargetPictures(ComboBox picker,Hero[] heroes,int offset = 0)
    {
        if (_sheetBattle?.Combat is not {} state || picker.ItemsSource is not string[] items) return;
        var rows = heroes.Select((h,i) => (Key:items[i+offset],Hero:h)).ToDictionary(x => x.Key,x => x.Hero);
        picker.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((label,_) =>
        {
            if (label != null && rows.TryGetValue(label,out var hero) && state.Heroes.Find(m => m.HeroId == hero.Id) is {} member)
                return TargetLabel(member);
            return new TextBlock { Text = label };
        });
    }

    private Control TargetLabel(EncounterMember member)
    {
        var path = string.IsNullOrWhiteSpace(member.ImagePath)
            ? member.Snapshot?.Monster?.ImagePaths.FirstOrDefault() ?? member.BattleHero?.ImagePath
            : member.ImagePath;
        var portrait = new Border
        {
            Width = 40, Height = 40, CornerRadius = new Avalonia.CornerRadius(6),
            ClipToBounds = true, Background = ThemeBrush("CardBrush")
        };
        if (TryLoadBitmap(path,96) is {} bitmap)
            portrait.Child = new Image { Source = bitmap, Stretch = Stretch.UniformToFill };
        else
            portrait.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(member.Name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(member.Name),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, FontSize = 18
            };
        return FieldRow("40,*",portrait,new StackPanel
        {
            Children =
            {
                new TextBlock { Text = member.Name, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = $"{member.HitPoints} / {member.MaxHitPoints} ♥", FontSize = 12 }
            }
        });
    }

    private Control TargetPicker(Encounter battle,EncounterMember actor)
    {
        if (!_targets.TryGetValue(actor.Id,out var ids)) _targets[actor.Id] = ids = [];
        var state = battle.ActiveCombat;
        var members = Combatants(state);
        ids.RemoveWhere(id => members.All(m => m.Id != id));
        int team = members.Find(m => ids.Contains(m.Id))?.Team ?? (actor.Team == 1 ? 2 : 1);
        var list = new StackPanel { Spacing = 4 };
        var options = new StackPanel { IsVisible = ids.Count > 0, Spacing = 4 };
        var toggle = ActionButton("Цель",() => options.IsVisible = !options.IsVisible);
        void Caption()
        {
            var names = members.Where(m => ids.Contains(m.Id)).Select(m => m.Name).ToList();
            toggle.Content = names.Count switch { 0 => "Цель", 1 => $"Цель · {names[0]}", _ => $"Целей · {names.Count}" };
            ToolTip.SetTip(toggle,string.Join(", ",names));
        }
        Button cycle = null!;
        void Refresh()
        {
            Caption();
            cycle.Content = $"Команда {team}";
            list.Children.Clear();
            foreach (var m in members.Where(m => m.Team == team))
            {
                var check = new CheckBox { Content = TargetLabel(m), IsChecked = ids.Contains(m.Id),
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
                Avalonia.Automation.AutomationProperties.SetName(check,m.Name);
                check.IsCheckedChanged += (_,_) =>
                {
                    if (check.IsChecked == true) ids.Add(m.Id); else ids.Remove(m.Id);
                    _hits.Remove((actor.Id,m.Id));
                    Caption();
                };
                list.Children.Add(check);
            }
        }
        cycle = ActionButton("",() => { team = team % Math.Max(2,state.TeamCount)+1; Refresh(); });
        cycle.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        options.Children.Add(FieldRow("Auto,*",cycle,new ScrollViewer { Content = list, MaxHeight = 240 }));
        var actions = new WrapPanel { ItemSpacing = 4 };
        actions.Children.Add(ActionButton("Вся команда",() => { ids.UnionWith(members.Where(m => m.Team == team).Select(m => m.Id)); Refresh(); }));
        actions.Children.Add(ActionButton("Все существа",() => { ids.UnionWith(members.Select(m => m.Id)); Refresh(); }));
        actions.Children.Add(ActionButton("Снять выбор",() =>
        {
            foreach (var id in ids) _hits.Remove((actor.Id,id));
            ids.Clear();
            Refresh();
        }));
        options.Children.Add(actions);
        Refresh();
        return new StackPanel { Children = { toggle,options } };
    }

    private void BattleNotice(string message) => ShowToast(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });

    private EncounterMember? Actor(Control link) =>
        link.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.Tag).OfType<EncounterMember>().FirstOrDefault()
        ?? _sheetBattle?.ActiveCombat.Heroes.Find(m => m.HeroId == _shownHero);

    private bool ApplyBattleRoll(EncounterMember? actor,SpellRoll? roll,bool attack = false,HomebrewSpell? spell = null, Dictionary<Guid,int>? rays = null)
    {
        var battle = _sheetBattle ?? (_combatPageShown ? _combatPageEncounter : null);
        if (actor == null || battle?.Combat is not {} state) return false;
        bool conditions = spell != null && CanApplyConditions(spell);
        if (!attack && !_store.Automation.CombatDamage && !conditions) return false;
        var members = Combatants(state);
        if (!members.Contains(actor)) return false;
        var targets = members.Where(m => _targets.GetValueOrDefault(actor.Id)?.Contains(m.Id) == true).ToArray();
        if (spell?.Target == SelfCast.TargetName || spell?.Targeting?.Group == TargetGroup.Self) targets = [actor];
        if (targets.Length == 0 && spell == null) return false;
        if (targets.Length == 0) { BattleNotice("Сначала выберите цель."); return true; }
        if (spell?.Targeting is {} rule && (!rule.AcceptsCount(rays?.Values.Sum() ?? targets.Length) ||
            targets.Any(t => !rule.Allows(actor,t))))
        { BattleNotice("Проверьте команды и количество выбранных целей или лучей."); return true; }
        if (rays != null)
        {
            if (rays.Count != targets.Length || targets.Any(t => !rays.ContainsKey(t.Id)))
            { BattleNotice("Выбор изменился. Откройте заклинание заново."); return true; }
            targets = targets.SelectMany(t => Enumerable.Repeat(t,rays[t.Id])).ToArray();
        }
        if (spell != null && actor.BattleHero?.Sheet is {} caster)
        {
            var auto = _store.Automation;
            var options = SpellScaling.Available(caster,spell,auto.SpellSlots).ToList();
            if (!SpellRules2014.Ready(caster,spell) || options.Count == 0)
            { BattleNotice("Проверьте подготовку и доступные ячейки в листе."); return true; }
            var slot = options[0];
            try { roll = spell.ForCaster(caster,slot.Rank,auto.Effects,targets.Any(t => t != actor)).Roll ?? roll; }
            catch (ArgumentException ex) { BattleNotice(ex.Message); return true; }
            if (slot.Rank > 0 && auto.SpellSlots) (slot.Pact ? caster.UsedPact : caster.UsedSlots)[slot.Rank-1]++;
            caster.Revision = Guid.NewGuid();
        }
        if (spell is { Level: > 0 } && actor.Snapshot?.Monster?.Spellcasting is {} casting &&
            casting.Slots.TryGetValue(spell.Level,out int max))
        {
            int used = actor.UsedSlots.GetValueOrDefault(spell.Level);
            if (used >= max) { BattleNotice("Нет свободных ячеек этого круга."); return true; }
            actor.UsedSlots[spell.Level] = used+1;
        }
        if (!_store.Automation.CombatDamage && !attack) roll = null;
        var (dice,total) = roll?.Roll() ?? (Array.Empty<int>(),0L);
        var report = new List<string>();
        foreach (var target in targets)
        {
            if (roll == null) break;
            if (rays != null && report.Count > 0) (dice,total) = roll.Roll();
            var key = (actor.Id,target.Id);
            var monster = target.Snapshot?.Monster;
            var hero = target.BattleHero;
            if (attack)
            {
                var stats = hero?.Sheet == null ? null : new HeroStats(hero.Sheet);
                var ac = stats?.Armor ?? monster?.ArmorClass;
                var result = dice[0] == 20 ? AttackResult.Critical :
                    dice[0] != 1 && total >= ac ? AttackResult.Hit : AttackResult.Miss;
                if (_store.Automation.CombatDamage) _hits[key] = result;
                var outcome = result == AttackResult.Critical ? "критическое попадание" :
                    ac == null ? "КД неизвестен, проверьте вручную" : result == AttackResult.Hit ? "попадание" : "промах";
                report.Add($"{target.Name} · {total} против КД {ac} · {outcome}");
                continue;
            }
            bool damage = roll.Kind == SpellRollKind.Damage;
            var applied = total;
            var hit = AttackResult.Hit;
            if (damage && spell == null && _hits.Remove(key,out var previous))
            {
                hit = previous;
                if (hit == AttackResult.Miss) { report.Add($"{target.Name} · нет попадания"); continue; }
                if (hit == AttackResult.Critical) applied += roll.Roll().Dice.Sum();
            }
            int amount = (int)Math.Clamp(applied,0,int.MaxValue);
            ApplyHealth(target,amount,damage,roll.DamageType,hit == AttackResult.Critical);
            report.Add($"{target.Name} · бросок {applied} → {target.HitPoints} ♥ (+{target.TempHitPoints})");
        }
        if (conditions)
        {
            report.AddRange(CombatConditions.ApplyEffects(actor,spell!.SelfCast?.Effects ?? []));
            foreach (var recipient in targets.Distinct())
                report.AddRange(CombatConditions.ApplyEffects(recipient,spell.TargetConditions?.Effects ?? []));
        }
        if (!attack)
        {
            SaveCombat(battle);
            if (_sheetBattle == null) ShowCombat(battle);
            else ShowSheet(actor.BattleHero!,_battleSheetTab);
        }
        BattleNotice((roll == null ? "" : $"Бросок · {total}\n")+string.Join("\n",report));
        return true;
    }

    private void ApplyHealth(EncounterMember target,int amount,bool damage,DamageType? type,bool critical = false)
    {
        if (target.BattleHero is { Sheet: {} sheet } hero)
        {
            SyncToSheet(target);
            var stats = new HeroStats(sheet);
            stats.ChangeHealth(amount,damage,damage ? type : null,critical);
            stats.Sync(hero);
            sheet.Revision = Guid.NewGuid();
            SetBattleHero(target,hero);
        }
        else if (!damage) CombatHealth.Heal(target,amount);
        else if (CombatHealth.ApplyDamage(target,amount,target.Snapshot?.Monster,type) is {} check)
            ShowConcentrationToast(target,check);
    }

    private int _battleSheetTab;
    private bool CanApplyConditions(HomebrewSpell spell) => _store.Automation.Effects &&
        (spell.TargetConditions?.Effects.Any(CombatConditions.IsCondition) == true ||
         spell.SelfCast?.Effects.Any(CombatConditions.IsCondition) == true);

    private void AddBattleSpell(StackPanel body,HomebrewSpell spell,EncounterMember? actor)
    {
        if (actor == null) return;
        var roll = spell.Roll;
        if (!CanApplyConditions(spell) && !_store.Automation.CombatDamage) return;
        if (roll == null && !CanApplyConditions(spell))
        {
            body.Children.Add(new TextBlock { Text = "Нет формулы урона или лечения. Ручной расчёт." });
            return;
        }
        var selected = _targets.GetValueOrDefault(actor.Id);
        var counts = new Dictionary<Guid,int>();
        if (_tabState != null)
        {
            bool self = spell.Target == SelfCast.TargetName || spell.Targeting?.Group == TargetGroup.Self;
            foreach (var m in Combatants(_tabState).Where(m => self ? actor == m : selected?.Contains(m.Id) == true))
            {
                if (spell.Targeting?.Mode == TargetMode.Rays)
                {
                    var n = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 1, FormatString = "0" };
                    counts[m.Id] = 1;
                    n.ValueChanged += (_,_) => counts[m.Id] = (int)(n.Value ?? 1);
                    body.Children.Add(FieldRow("*,140",TargetLabel(m),Field("Лучей",n)));
                }
                else body.Children.Add(TargetLabel(m));
            }
        }
        body.Children.Add(ActionButton("Применить",() =>
        {
            CloseDialog(body);
            ApplyBattleRoll(actor,roll,spell:spell,rays:spell.Targeting?.Mode == TargetMode.Rays ? counts : null);
        },true));
    }
}
