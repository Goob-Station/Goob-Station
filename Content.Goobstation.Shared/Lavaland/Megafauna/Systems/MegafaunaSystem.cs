using Content.Goobstation.Shared.Lavaland.Aggression;
using Content.Goobstation.Shared.Lavaland.Megafauna.Components;
using Content.Goobstation.Shared.Lavaland.Megafauna.Selectors;
using Content.Goobstation.Shared.Lavaland.MobPhases;
using Content.Shared.Mobs.Systems;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Systems;

public sealed partial class MegafaunaSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private MobPhasesSystem _phases = default!;

    protected override string SawmillName => "megafauna";

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MegafaunaAiComponent>();
        while (query.MoveNext(out var uid, out var ai))
        {
            if (!ai.Active || _phases.IsTransitioning(uid)) continue;

            // TODO when there's more than just hierophant make this a CPU job or make it parallel idk whatever is faster
            // Commenting on this TO DO above, that's kinda stupid to do, would break prediction and also would only give a very negligible improvement.
            // Unless an admin spams bosses, it's unlikely people will be fighting multiple bosses at the same time.
            // If you're reading this and want to tackle it though, be my guest.
            var selectors = new Dictionary<TimeSpan, MegafaunaSelector>(ai.Schedule);
            foreach (var (time, action) in selectors)
            {
                if (time > _timing.CurTime) continue;

                var random = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(uid));
                var args = new MegafaunaCalculationBaseArgs(uid, EntityManager, _protoMan, Log, random);
                var actionTime = action.Invoke(args);
                ai.Schedule.Remove(time);

                // Add next action to this thread
                actionTime = Math.Max(Math.Abs(actionTime), 0.02f);
                var delayTime = ai.ActionDelaySelector.Get(args);
                var nextAction = _timing.CurTime + TimeSpan.FromSeconds(actionTime + delayTime);
                ai.Schedule.Add(nextAction, ai.Selector);
            }
        }
    }
}
