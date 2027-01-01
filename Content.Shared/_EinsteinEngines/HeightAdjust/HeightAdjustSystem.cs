// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._EinsteinEngines.HeightAdjust;

public sealed class HeightAdjustSystem : EntitySystem
{
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedContentEyeSystem _eye = default!;
    [Dependency] private readonly SharedHumanoidAppearanceSystem _appearance = default!;
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly INetManager _net = default!;

    private const float MaxHitboxRadius = 0.49f;

    /// <summary>
    ///     Changes the density of fixtures and zoom of eyes based on a provided float scale
    /// </summary>
    /// <param name="uid">The entity to modify values for</param>
    /// <param name="scale">The scale to multiply values by</param>
    /// <returns>True if all operations succeeded</returns>
    public bool SetScale(EntityUid uid, float scale)
    {
        return SetScale(uid, new Vector2(scale, scale));
    }

    /// <summary>
    ///     Changes the density of fixtures and zoom of eyes based on a provided Vector2 scale
    /// </summary>
    /// <param name="uid">The entity to modify values for</param>
    /// <param name="scale">The scale to multiply values by</param>
    /// <returns>True if all operations succeeded</returns>
    public bool SetScale(EntityUid uid, Vector2 scale)
    {
        if (_net.IsClient)
            return false;

        var succeeded = true;

        if (TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
        {
            _appearance.SetScale(uid, scale, humanoid: humanoid);
            scale = new Vector2(humanoid.Width, humanoid.Height);
        }
        else
            succeeded = false;

        var avg = (scale.X + scale.Y) / 2;
        var adjusted = EnsureComp<HeightAdjustedComponent>(uid);

        if (_config.GetCVar(CCVars.HeightAdjustModifiesZoom) && EntityManager.TryGetComponent<ContentEyeComponent>(uid, out var eye))
        {
            _eye.SetMaxZoom(uid, eye.MaxZoom / adjusted.ZoomScale * avg);
            adjusted.ZoomScale = avg;
        }
        else
            succeeded = false;

        if (_config.GetCVar(CCVars.HeightAdjustModifiesHitbox) && EntityManager.TryGetComponent<FixturesComponent>(uid, out var fixtures))
        {
            foreach (var (id, fixture) in fixtures.Fixtures)
            {
                var radius = fixture.Shape.Radius / adjusted.HitboxScales.GetValueOrDefault(id, 1f);
                var factor = MathF.Min(avg, MathF.Max(MaxHitboxRadius / radius, 1f));
                _physics.SetRadius(uid, id, fixture, fixture.Shape, radius * factor);
                adjusted.HitboxScales[id] = factor;
            }
        }
        else
            succeeded = false;

        RaiseLocalEvent(uid, new HeightAdjustedEvent { NewScale = scale });

        return succeeded;
    }
}
