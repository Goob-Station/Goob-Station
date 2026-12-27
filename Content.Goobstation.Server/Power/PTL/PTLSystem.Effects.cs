using System.Numerics;
using Content.Goobstation.Shared.Power.PTL;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;

namespace Content.Goobstation.Server.Power.PTL;

public sealed partial class PTLSystem
{
    private readonly HashSet<Entity<MobStateComponent>> _flashCandidates = new();

    private void FlashOnlookers(Entity<PTLComponent> ent, MapCoordinates bore, Vector2 direction, double power)
    {
        var ptl = ent.Comp;
        if (power <= ptl.EyeDamageThreshold)
            return;

        var ratio = (float) (power / ptl.EyeDamageThreshold);
        var range = MathF.Min(ratio, ptl.MaxFlashRange);
        var intensity = MathF.Min(ratio, ptl.MaxFlashIntensity);

        _flashCandidates.Clear();
        _lookup.GetEntitiesInRange(bore, range, _flashCandidates);

        foreach (var mob in _flashCandidates)
        {
            if (_mobState.IsDead(mob, mob.Comp))
                continue;

            var (mobPos, mobRot) = _transform.GetWorldPositionRotation(mob.Owner);
            var fromBore = mobPos - bore.Position;
            if (Vector2.Dot(fromBore, direction) <= 0)
                continue;

            var toBore = fromBore.LengthSquared() > 0.0001f ? Vector2.Normalize(-fromBore) : -direction;
            var facing = Vector2.Dot(mobRot.ToWorldVec(), toBore);
            if (facing <= 0)
                continue;

            if (!_examine.InRangeUnOccluded(mob, bore, range))
                continue;

            var mobIntensity = intensity * facing;
            var pierces = mobIntensity > ptl.FlashProtectionLevel;
            _flash.Flash(mob, null, ent.Owner, ptl.FlashDurationPerIntensity * mobIntensity, 1f, displayPopup: false, ignoreProtection: pierces);

            if (pierces)
                _blindable.AdjustEyeDamage(mob.Owner, 1);
        }
    }

    private void UpdateRadiation(Entity<PTLComponent> ent, double power)
    {
        if (!_radQuery.TryComp(ent, out var rad))
            return;

        var ptl = ent.Comp;
        rad.Intensity = power > ptl.RadiationThreshold
            ? (float) (power / ptl.RadiationThreshold) * ptl.RadiationPerThreshold
            : 0f;
        rad.Enabled = rad.Intensity > 0;
    }
}
