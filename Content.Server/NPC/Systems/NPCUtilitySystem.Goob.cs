using Content.Server.NPC.Queries.Considerations;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCUtilitySystem
{
    private float GetExternalScore(NPCBlackboard blackboard, EntityUid owner, EntityUid target, UtilityConsideration consideration)
    {
        var ev = new UtilityConsiderationScoreEvent(blackboard, owner, target, consideration);
        RaiseLocalEvent(ref ev);

        if (!ev.Handled)
            throw new NotImplementedException();

        return ev.Score;
    }
}

[ByRefEvent]
public record struct UtilityConsiderationScoreEvent(
    NPCBlackboard Blackboard,
    EntityUid Owner,
    EntityUid Target,
    UtilityConsideration Consideration)
{
    public float Score;
    public bool Handled;
}
