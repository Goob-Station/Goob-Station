using System.Numerics;
using Content.Shared._DV.Carrying;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Goobstation.Client.Carrying;

public sealed partial class PiggybackVisualsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly Vector2 RiderLift = new(0f, 0.35f);

    private readonly Dictionary<EntityUid, Vector2> _applied = new();

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<BeingCarriedComponent> ent, ref ComponentShutdown args)
    {
        Restore(ent);
    }

    private void Restore(EntityUid uid)
    {
        if (!_applied.Remove(uid, out var applied) || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        _sprite.SetOffset((uid, sprite), sprite.Offset - applied);
        sprite.EnableDirectionOverride = false;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var eyeRotation = _eye.CurrentEye.Rotation;
        var query = EntityQueryEnumerator<BeingCarriedComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var carried, out var sprite))
        {
            if (!carried.Piggyback)
            {
                Restore(uid);
                continue;
            }

            if (Exists(carried.Carrier))
            {
                sprite.EnableDirectionOverride = true;
                sprite.DirectionOverride = (_transform.GetWorldRotation(carried.Carrier) + eyeRotation).GetCardinalDir();
            }

            var applied = _applied.GetValueOrDefault(uid);
            if (applied == RiderLift)
                continue;

            _sprite.SetOffset((uid, sprite), sprite.Offset - applied + RiderLift);
            _applied[uid] = RiderLift;
        }
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _applied.Clear();
    }
}
