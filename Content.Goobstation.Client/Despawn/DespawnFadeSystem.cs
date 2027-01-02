using Content.Client.Light.Components;
using Content.Goobstation.Shared.Despawn;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Despawn;

public sealed partial class DespawnFadeSystem : SharedDespawnFadeSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    protected override bool ControlsDespawn(EntityUid uid)
    {
        return IsClientSide(uid);
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<DespawnFadeComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.Started = _timing.RealTime;

        if (HasComp<AnimationPlayerComponent>(ent))
            return;

        if (TryComp(ent, out PointLightComponent? light) && !HasComp<LightFadeComponent>(ent) && !HasComp<LightBehaviourComponent>(ent))
            ent.Comp.Energy = light.Energy;

        if (TryComp(ent, out SpriteComponent? sprite))
            ent.Comp.Alpha = sprite.Color.A;
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<DespawnFadeComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            Apply(ent, 1f);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var query = EntityQueryEnumerator<DespawnFadeComponent>();
        while (query.MoveNext(out var uid, out var fade))
        {
            var elapsed = (float) (_timing.RealTime - fade.Started).TotalSeconds;
            Apply((uid, fade), 1f - Math.Clamp(elapsed / MathF.Max(fade.Duration, 0.01f), 0f, 1f));
        }
    }

    private void Apply(Entity<DespawnFadeComponent> ent, float strength)
    {
        if (ent.Comp.Energy is { } energy && TryComp(ent, out PointLightComponent? light))
            _light.SetEnergy(ent, energy * strength, light);

        if (ent.Comp.Alpha is { } alpha && TryComp(ent, out SpriteComponent? sprite))
            _sprite.SetColor((ent.Owner, sprite), sprite.Color.WithAlpha(alpha * strength));
    }
}
