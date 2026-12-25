using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.NPC.HTN.PrimitiveTasks.Operators.Specific;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.NPC.HTN.PrimitiveTasks.Operators;

public sealed partial class TendTargetOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private SharedTransformSystem _transform = default!;

    private const string StartPositionKey = "TendStartPosition";
    private const string NextTickKey = "TendNextTick";

    [DataField]
    public string TargetKey = "Target";

    [DataField]
    public string RangeKey = "InteractRange";

    [DataField(required: true)]
    public string DoneKey = string.Empty;

    [DataField(required: true)]
    public EntityEventArgs TickEvent = default!;

    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(0.5);

    [DataField]
    public float MovementThreshold = 0.4f;

    public override void Initialize(IEntitySystemManager sysManager)
    {
        base.Initialize(sysManager);
        _transform = sysManager.GetEntitySystem<SharedTransformSystem>();
    }

    public override void Startup(NPCBlackboard blackboard)
    {
        base.Startup(blackboard);

        blackboard.Remove<bool>(DoneKey);
        blackboard.SetValue(NextTickKey, _timing.CurTime + TickInterval);

        if (blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager))
            blackboard.SetValue(StartPositionKey, _transform.GetMapCoordinates(target));
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        if (IsDone(blackboard))
            return HTNOperatorStatus.Finished;

        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager)
            || !_entManager.EntityExists(target)
            || !blackboard.TryGetValue<MapCoordinates>(StartPositionKey, out var start, _entManager))
        {
            return HTNOperatorStatus.Failed;
        }

        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var targetPos = _transform.GetMapCoordinates(target);
        var ownerPos = _transform.GetMapCoordinates(owner);
        var range = blackboard.GetValueOrDefault<float>(RangeKey, _entManager);

        if (targetPos.MapId != start.MapId
            || targetPos.MapId != ownerPos.MapId
            || (targetPos.Position - start.Position).Length() > MovementThreshold
            || (targetPos.Position - ownerPos.Position).Length() > range)
        {
            return HTNOperatorStatus.Failed;
        }

        var now = _timing.CurTime;
        if (now >= blackboard.GetValueOrDefault<TimeSpan>(NextTickKey, _entManager))
        {
            blackboard.SetValue(NextTickKey, now + TickInterval);
            _entManager.EventBus.RaiseLocalEvent(owner, new HTNRaisedEvent(owner, target, TickEvent));
        }

        return IsDone(blackboard) ? HTNOperatorStatus.Finished : HTNOperatorStatus.Continuing;
    }

    private bool IsDone(NPCBlackboard blackboard)
    {
        return blackboard.TryGetValue<bool>(DoneKey, out var done, _entManager) && done;
    }
}
