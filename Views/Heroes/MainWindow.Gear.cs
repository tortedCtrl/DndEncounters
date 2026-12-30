using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private Button Trash(Action remove) => Trash("Удалить предмет", remove);

    private Button Trash(string label, Action remove)
    {
        var b = ActionButton(label, () => {});
        b.Click += (_,_) =>
        {
            if (Equals(b.Content,"Удалить?")) remove();
            else b.Content = "Удалить?";
        };
        return b;
    }

    private Control GearControls(CharacterSheet s,Gear g,Action<Action> apply,bool compact = false)
    {
        var row = HeroRow();
        if (!Loadout2014.Wearable(g)) return row;
        bool equipped = Loadout2014.Equipped(g);
        if (g.Paired)
        {
            row.Children.Add(ActionButton("Снять с правой",() => apply(() => Loadout2014.Release(g,false))));
            row.Children.Add(ActionButton("Снять с левой",() => apply(() => Loadout2014.Release(g,true))));
            return row;
        }
        void Action(string title,bool off)
        {
            var reason = Loadout2014.Block(s,g,off);
            var button = ActionButton(title,() => apply(() => Loadout2014.Equip(s,g,off)),true);
            if (reason != null) { button.IsEnabled = false; ToolTip.SetTip(button,reason); }
            row.Children.Add(button);
            if (!compact && reason != null && !off && !equipped) row.Children.Add(EditorNoteText(reason));
        }
        TextBlock EditorNoteText(string value) => new SelectableTextBlock() { Text = value,TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        if (equipped)
        {
            string hand = Loadout2014.Both(s,g) ? "обе руки" : Loadout2014.Left(g) ? "левая рука" : g.Held ? "правая рука" : "надето";
            var remove = ActionButton("Снять",() => apply(() => Loadout2014.Remove(g)));
            ToolTip.SetTip(remove,hand);
            row.Children.Add(remove);
        }
        if (!equipped || g.LeftHand) Action(g.LeftHand ? "В правую руку" : "Экипировать",false);
        if (!g.LeftHand && Loadout2014.Offhand(s,g)) Action("В левую руку",true);
        if (!compact && Loadout2014.Strength(g) is > 0 and var strength)
            row.Children.Add(EditorNoteText($"СИЛ {strength}" + (Loadout2014.Slowed(s,g,new HeroStats(s).Abilities["Сила"]) ? " · скорость −10 фт." : "")));
        return row;
    }
}
