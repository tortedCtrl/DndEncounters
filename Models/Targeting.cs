namespace DndEncounters;

public enum TargetGroup { Any, Self, Ally, OtherAlly, Enemy, Other, All, Object, Point, Willing, Attacker, Dead }
public enum TargetMode { Unspecified, Single, Multiple, Area, Rays }
public enum AreaShape { None, Sphere, Cone, Cube, Cylinder, Line, Circle, Square, Wall, Hemisphere, Ring }

public sealed record Targeting(TargetGroup Group, TargetMode Mode, int Limit, AreaShape Shape,
    string Reach, string Size, string Width, string Height)
{
    internal bool Allows(EncounterMember actor, EncounterMember target) => Group switch
    {
        TargetGroup.Self => actor == target,
        TargetGroup.Ally => actor.Team == target.Team,
        TargetGroup.OtherAlly => actor != target && actor.Team == target.Team,
        TargetGroup.Enemy => actor.Team != target.Team,
        TargetGroup.Other => actor != target,
        TargetGroup.Object or TargetGroup.Point => Mode == TargetMode.Area,
        _ => true
    };

    internal bool AcceptsCount(int count) => count > 0 && (Mode == TargetMode.Single ? count == 1 :
        Limit == 0 || count <= Limit);
}
