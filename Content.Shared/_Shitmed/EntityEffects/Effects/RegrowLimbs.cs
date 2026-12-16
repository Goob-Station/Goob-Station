using Content.Shared.EntityEffects;
using System.Numerics;
using Content.Shared._Shitmed.Damage;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Shitmed.EntityEffects.Effects;

public sealed partial class RegrowLimb : EntityEffectBase<RegrowLimb>
{
    /// <summary>
    ///  damage to apply to the  limb
    /// </summary>
    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>
    /// if true will trigger multiple times regrowing all limbs on one trigger
    /// </summary>
    [DataField]
    public bool Multiple;
    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-adjust-Likb-regrow");
}

public sealed class RegrowLimbEffectSystem : EntityEffectSystem<BodyComponent, RegrowLimb>
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<RegrowLimb> args)
    {
        if (_net.IsClient)
            return;

        if (!TryFindMissingPart(ent, null, out _))
            return;

        var grown = new HashSet<EntityUid>();
        while (TryFindMissingPart(ent, grown.Count == 0 ? null : grown, out var missing))
        {
            var part = Spawn(missing.Proto, new EntityCoordinates(missing.Parent, Vector2.Zero));
            if (!_body.TryCreatePartSlotAndAttach(missing.Parent, missing.Slot, part, missing.Type, missing.Symmetry))
            {
                Del(part);
                break;
            }

            grown.Add(part);
            if (!args.Effect.Multiple)
                break;
        }

        if (grown.Count == 0)
            return;

        _body.RestoreMissingOrgans(ent.Owner);

        if (args.Effect.Damage is { } damage)
        {
            foreach (var part in grown)
            {
                _damageable.TryChangeDamage(ent.Owner,
                    damage,
                    ignoreResistances: true,
                    interruptsDoAfters: false,
                    targetPart: _body.GetTargetBodyPart(part),
                    splitDamage: SplitDamageBehavior.None,
                    canMiss: false);
            }
        }

    }
    private bool TryFindMissingPart(Entity<BodyComponent> ent, HashSet<EntityUid>? parents, out MissingPart missing)
    {
        missing = default;

        if (!TryComp<BodyComponent>(ent, out var body) ||
            body.Prototype is not { } protoId ||
            !_prototype.TryIndex(protoId, out var prototype) ||
            !_body.TryGetRootPart(ent, out var root, body))
            return false;

        var visited = new HashSet<string> { prototype.Root };
        var frontier = new Queue<(string Slot, EntityUid Part)>();
        frontier.Enqueue((prototype.Root, root.Value.Owner));

        while (frontier.TryDequeue(out var current))
        {
            foreach (var connection in prototype.Slots[current.Slot].Connections)
            {
                if (!visited.Add(connection))
                    continue;

                if (_container.TryGetContainer(current.Part, SharedBodySystem.GetPartSlotContainerId(connection), out var container) &&
                    container.ContainedEntities.Count > 0)
                {
                    frontier.Enqueue((connection, container.ContainedEntities[0]));
                    continue;
                }

                if (parents != null && !parents.Contains(current.Part))
                    continue;

                if (prototype.Slots[connection].Part is not { } partProto ||
                    !_prototype.Index(partProto).TryGetComponent<BodyPartComponent>(out var part, Factory))
                    continue;

                missing = new MissingPart(current.Part, connection, partProto, part.PartType, part.Symmetry);
                return true;
            }
        }

        return false;
    }

    private readonly record struct MissingPart(
        EntityUid Parent,
        string Slot,
        EntProtoId Proto,
        BodyPartType Type,
        BodyPartSymmetry Symmetry);
}
