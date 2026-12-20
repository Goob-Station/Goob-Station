using Content.Shared.Chat;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Map;
using System.Numerics;

namespace Content.Goobstation.Shared.Orbiting;

/// <summary>
/// Spawns a ring of orbiting entities around the entity.
/// </summary>
public sealed partial class OrbitingRingSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private OrbitingSystem _orbiting = default!;
    [Dependency] private INetManager _net = default!;

    [SubscribeLocalEvent]
    private void OnRingSpawn(Entity<OrbitingRingComponent> ent, ref OrbitingRingEvent args)
    {
        var distance = args.Distance ?? ent.Comp.Distance;
        var proto = args.Prototype ?? ent.Comp.Prototype;

        SpawnRing(ent, distance, proto);
        args.Handled = true;
    }

    private void SpawnRing(Entity<OrbitingRingComponent> ent, float distance, EntProtoId proto)
    {
        var coords = new EntityCoordinates(ent, Vector2.Zero);

        for (var i = 0; i < ent.Comp.Count; i++)
        {
            var angle = MathF.Tau * i / ent.Comp.Count;
            var spawned = PredictedSpawnAttachedTo(proto, coords);
            _orbiting.StartOrbit(spawned, ent, angle, distance, ent.Comp.GrowSpeed, ent.Comp.RotationSpeed);
        }

        _audio.PlayPredicted(ent.Comp.Sound, ent, ent);

        // You'd understand if you knew the situations this will be used in.
        // Heretic and wizard get to use cool LARP lines when using actions so this is fine.
        if (ent.Comp.Speech is { } speech && _net.IsServer)
        {
            _chat.TrySendInGameICMessage(ent, Loc.GetString(speech), InGameICChatType.Speak, false);
        }
    }
}
