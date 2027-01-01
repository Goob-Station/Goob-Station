using System.Numerics;
using Content.Goobstation.Client.Atmos;
using Robust.Shared.Map.Components;

namespace Content.Goobstation.Client.Particles;

public sealed partial class ParticleSystem
{
    [Dependency] private AirFlowSystem _airFlow = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;

    private const float AirflowSpeed = 2f;
    private const float AirflowResponse = 4f;

    private EmitterAirflow? GetAirflow(ActiveEmitter emitter)
    {
        if (!emitter.Proto.AffectedByAirflow
            || !_airFlow.AnyFlow
            || !_mapSystem.TryFindGridAt(emitter.MapCoords, out var grid, out MapGridComponent? gridComp)
            || _airFlow.GetFlows(grid) is not { } flows)
            return null;

        var (_, rotation, inverse) = _transform.GetWorldPositionRotationInvMatrix(grid);
        return new EmitterAirflow(flows, inverse, rotation, gridComp.TileSize);
    }

    private static void ApplyAirflow(ParticleData p, ActiveEmitter emitter, EmitterAirflow? airflow, float dt, float eyeAngle)
    {
        var target = Vector2.Zero;
        if (airflow is { } air && !p.Grounded)
        {
            var local = Vector2.Transform(ComputeParticleWorldPos(p, emitter, eyeAngle), air.Inverse) / air.TileSize;
            var tile = new Vector2i((int) MathF.Floor(local.X), (int) MathF.Floor(local.Y));
            if (air.Flows.TryGetValue(tile, out var flow))
                target = WorldToScreen(air.Rotation.RotateVec(flow.Velocity), eyeAngle) * AirflowSpeed;
        }

        if (target == Vector2.Zero && p.AirVelocity == Vector2.Zero)
            return;

        p.AirVelocity = p.Grounded
            ? Vector2.Zero
            : Vector2.Lerp(p.AirVelocity, target, 1f - MathF.Exp(-AirflowResponse * dt));
        p.LocalOffset += p.AirVelocity * dt;
    }

    private readonly record struct EmitterAirflow(
        IReadOnlyDictionary<Vector2i, AirFlowSystem.Flow> Flows,
        Matrix3x2 Inverse,
        Angle Rotation,
        float TileSize);
}
