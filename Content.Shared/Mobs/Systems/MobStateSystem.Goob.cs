using Content.Goobstation.Common.Medical;
using Content.Shared.Mobs.Components;

namespace Content.Shared.Mobs.Systems;

public partial class MobStateSystem
{
    public bool IsSoftCritical(EntityUid uid, MobStateComponent? component = null)
    {
        return IsCritical(uid, component)
            && TryComp(uid, out SoftCritComponent? softCrit)
            && softCrit.LifeStage <= ComponentLifeStage.Running;
    }

    private void CheckCrawl(EntityUid target, MobStateComponent component, CancellableEntityEventArgs args)
    {
        if (!IsSoftCritical(target, component))
            CheckAct(target, component, args);
    }
}
