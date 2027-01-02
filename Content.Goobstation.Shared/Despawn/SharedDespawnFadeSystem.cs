using Robust.Shared.Spawners;

namespace Content.Goobstation.Shared.Despawn;

public abstract partial class SharedDespawnFadeSystem : EntitySystem
{
    private const float FadeTime = 0.25f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TimedDespawnComponent>();
        while (query.MoveNext(out var uid, out var despawn))
        {
            if (!ControlsDespawn(uid))
                continue;

            var fading = HasComp<DespawnFadeComponent>(uid);
            if (despawn.Lifetime > FadeTime)
            {
                if (fading)
                    RemCompDeferred<DespawnFadeComponent>(uid);

                continue;
            }

            if (fading || despawn.Lifetime <= 0f)
                continue;

            var fade = AddComp<DespawnFadeComponent>(uid);
            fade.Duration = despawn.Lifetime;
            Dirty(uid, fade);
        }
    }

    protected abstract bool ControlsDespawn(EntityUid uid);
}
