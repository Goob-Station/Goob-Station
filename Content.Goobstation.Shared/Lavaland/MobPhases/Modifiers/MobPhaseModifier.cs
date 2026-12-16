using JetBrains.Annotations;

namespace Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

/// <summary>
/// Changes something on a mob when it enters a phase. Does not actually add them, only changes them, so the mob must already have one for it to work.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class MobPhaseModifier
{
    public abstract void Apply(EntityUid uid, IEntityManager entMan);
}
