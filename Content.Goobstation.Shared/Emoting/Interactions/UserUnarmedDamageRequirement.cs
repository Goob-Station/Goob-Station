using Content.Shared.Damage.Prototypes;
using Content.Shared.InteractionVerbs;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Emoting.Interactions;

[Serializable, NetSerializable]
public sealed partial class UserUnarmedDamageRequirement : InvertableInteractionRequirement
{
    [DataField(required: true)]
    public ProtoId<DamageTypePrototype> DamageType;

    public override bool IsMet(InteractionArgs args, InteractionVerbPrototype proto, InteractionAction.VerbDependencies deps)
    {
        var dealsType = deps.EntMan.TryGetComponent<MeleeWeaponComponent>(args.User, out var melee)
            && melee.Damage.DamageDict.TryGetValue(DamageType, out var amount)
            && amount > 0;

        return dealsType ^ Inverted;
    }
}
