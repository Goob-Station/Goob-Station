using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

/// <summary>
/// Lets you change the damageModifier and damageContainer of a mob when changing phases.
/// </summary>
public sealed partial class DamageablePhaseModifier : MobPhaseModifier
{
    [DataField]
    public ProtoId<DamageModifierSetPrototype>? DamageModifierSet;

    [DataField]
    public ProtoId<DamageContainerPrototype>? DamageContainer;

    public override void Apply(EntityUid uid, IEntityManager entMan)
    {
        var damageable = entMan.System<DamageableSystem>();

        if (DamageModifierSet is { } modifierSet)
        {
            damageable.SetDamageModifierSetId(uid, modifierSet);
        }

        if (DamageContainer is { } container)
        {
            damageable.SetDamageContainerID(uid, container);
        }
    }
}
