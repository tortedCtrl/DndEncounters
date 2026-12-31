using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private void InsertCondition(TextBox input)
    {
        int start = Math.Min(input.SelectionStart,input.SelectionEnd);
        int end = Math.Max(input.SelectionStart,input.SelectionEnd);
        var name = Select(CreatureChoices.Conditions,"Состояние");
        name.SelectedIndex = 0;
        var action = Select(["Наложить","Снять"],"Действие");
        action.SelectedIndex = 0;
        var fields = new StackPanel { Spacing = 6 };
        var read = EndFields(fields,null,()=>{});
        action.SelectionChanged += (_,_) => fields.IsVisible = action.SelectedIndex == 0;
        var panel = new StackPanel { Spacing = 10, Children = { action,name,fields } };
        panel.Children.Add(ActionButton("Вставить",() =>
        {
            var link = new ConditionAction((string)name.SelectedItem!,action.SelectedIndex == 1,fields.IsVisible ? read() : null);
            input.SelectionStart = start;
            input.SelectionEnd = end;
            input.SelectedText = $"**{link.Text}**";
            input.CaretIndex = start + link.Text.Length + 4;
            CloseDialog(panel);
            input.Focus();
        },true));
        ShowSpellWindow("Состояние цели",panel,modal:true);
    }

    private void ApplyConditionLink(EncounterMember? actor,ConditionAction action)
    {
        var battle = _sheetBattle ?? (_combatPageShown ? _combatPageEncounter : null);
        if (battle?.Combat is not {} state || actor == null)
        {
            ShowSpellWindow(action.Name,CreateFormattedTextBlock(SheetView.Condition(action.Name)));
            return;
        }
        var members = Combatants(state).Where(m => _targets.GetValueOrDefault(actor.Id)?.Contains(m.Id) == true).ToArray();
        if (members.Length == 0) { BattleNotice("Сначала выберите цель."); return; }
        var report = members.Select(m => CombatConditions.Apply(m,action.Name,action.Remove,action.End)).ToArray();
        SaveCombat(battle);
        if (_sheetBattle == null) ShowCombat(battle);
        else ShowSheet(actor.BattleHero!,_battleSheetTab);
        BattleNotice(string.Join("\n",report));
    }

    private Func<ConditionEnd?> EndFields(StackPanel parent,ConditionEnd? saved,Action refresh,EncounterMember? member = null)
    {
        var mode = Select(["Вручную","Спасбросок в начале хода","Через несколько ходов"],"Снятие");
        mode.SelectedIndex = saved == null ? 0 : saved.Turns > 0 ? 2 : 1;
        var ability = Select(MonsterRules.AbilityNames,"Характеристика");
        ability.SelectedIndex = Math.Max(0,Array.IndexOf(MonsterRules.AbilityNames,saved?.Ability));
        var dc = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = saved is { Difficulty: > 0 } ? saved.Difficulty : 10, FormatString = "0" };
        var turns = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = saved is { Turns: > 0 } ? saved.Turns : 1, FormatString = "0" };
        var check = FieldRow("*,*",Field("Характеристика",ability),Field("СЛ",dc));
        NumericUpDown? bonus = null;
        if (member != null && member.BattleHero == null && member.Snapshot?.Monster == null)
        {
            bonus = new NumericUpDown { Minimum = int.MinValue, Maximum = int.MaxValue, FormatString = "0" };
            void LoadBonus() => bonus.Value = ability.SelectedItem is string key && member.SaveBonuses.TryGetValue(key,out var value) ? value : null;
            LoadBonus();
            ability.SelectionChanged += (_,_) => LoadBonus();
        }
        var duration = Field("Снять в начале указанного по счёту хода цели",turns);
        parent.Children.Add(Field("Условие снятия",mode));
        var saveFields = new StackPanel { Children = { check } };
        if (bonus != null) saveFields.Children.Add(Field("Бонус спасброска героя без листа · пусто для ручной проверки",bonus));
        parent.Children.Add(saveFields);
        parent.Children.Add(duration);
        void Update()
        {
            saveFields.IsVisible = mode.SelectedIndex == 1;
            duration.IsVisible = mode.SelectedIndex == 2;
        }
        Update();
        mode.SelectionChanged += (_,_) => { Update(); refresh(); };
        ability.SelectionChanged += (_,_) => refresh();
        dc.ValueChanged += (_,_) => refresh();
        turns.ValueChanged += (_,_) => refresh();
        ConditionEnd Save()
        {
            var key = (string)ability.SelectedItem!;
            if (bonus != null && member != null)
            {
                if (bonus.Value is {} value) member.SaveBonuses[key] = (int)value;
                else member.SaveBonuses.Remove(key);
            }
            return new ConditionEnd(key,(int)(dc.Value ?? 10));
        }
        return () => mode.SelectedIndex switch
        {
            1 => Save(),
            2 => new ConditionEnd(Turns:(int)(turns.Value ?? 1)),
            _ => null
        };
    }

    private WrapPanel ConditionButtons(Encounter battle,EncounterMember member)
    {
        var buttons = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        var active = CombatConditions.Names(member);
        void Edit(string? current)
        {
            var panel = new StackPanel { Spacing = 10 };
            var names = CreatureChoices.Conditions.Where(n => !active.Contains(n)).ToArray();
            var choice = Select(names.Select(n => CombatConditions.Immune(member,n) ? $"{n} · иммунитет" : n),"Состояние");
            if (current == null) panel.Children.Add(choice);
            var description = new TextBlock { TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(description);
            var read = EndFields(panel,current == null ? null : CombatConditions.Ends(member).GetValueOrDefault(current),()=>{},member);
            string? Name() => current ?? names.ElementAtOrDefault(choice.SelectedIndex);
            void Change(bool remove)
            {
                if (Name() is not {} name) return;
                var text = CombatConditions.Apply(member,name,remove,remove ? null : read());
                CloseDialog(panel);
                SaveCombat(battle);
                if (_sheetBattle == null) ShowCombat(battle);
                else ShowSheet(member.BattleHero!,_battleSheetTab);
                BattleNotice(text);
            }
            var apply = ActionButton(current == null ? "Наложить" : "Сохранить условие",()=>Change(false),true);
            panel.Children.Add(apply);
            if (current != null) panel.Children.Add(ActionButton("Снять состояние",()=>Change(true)));
            void Update()
            {
                var name = Name();
                description.Text = name == null ? "Выберите состояние" : SheetView.Condition(name);
                apply.IsEnabled = name != null && !CombatConditions.Immune(member,name);
            }
            choice.SelectionChanged += (_,_) => Update();
            choice.SelectedIndex = Array.FindIndex(names,n => !CombatConditions.Immune(member,n));
            Update();
            ShowSpellWindow(current ?? "Наложить состояние",panel,modal:true);
        }
        buttons.Children.Add(ActionButton("+ Состояние",()=>Edit(null)));
        foreach (var name in active.Order())
        {
            var button = ActionButton(name,()=>Edit(name),true);
            ToolTip.SetTip(button,CombatConditions.Ends(member).GetValueOrDefault(name)?.Label ?? "Снятие вручную");
            buttons.Children.Add(button);
        }
        return buttons;
    }
}
