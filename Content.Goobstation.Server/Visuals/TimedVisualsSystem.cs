using Content.Goobstation.Shared.Visuals;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Visuals;

public sealed partial class TimedVisualsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public void Activate(Entity<TimedVisualsComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.EndTime != null)
            return;

        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        _appearance.SetData(ent, TimedVisualsKey.Active, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TimedVisualsComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.EndTime is not { } end || _timing.CurTime < end)
                continue;

            comp.EndTime = null;
            _appearance.SetData(uid, TimedVisualsKey.Active, false);
        }
    }
}
