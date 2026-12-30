// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Shared.Light;

/// <summary>
/// Sunlight geometry for the client's view regions. The simulation timestamp lets the client
/// reproject moving shadows between server samples.
/// </summary>
[Serializable, NetSerializable]
public sealed class StationSunlightEvent(Vector2 direction, SunlightRegion[] regions,
    TimeSpan sampleTime = default, Angle angularVelocity = default, SunlightProjectionSet[]? projections = null) : EntityEventArgs
{
    public readonly Vector2 Direction = direction;
    public readonly SunlightRegion[] Regions = regions;
    public readonly TimeSpan SampleTime = sampleTime;
    public readonly Angle AngularVelocity = angularVelocity;
    public readonly SunlightProjectionSet[] Projections = projections ?? [];

    /// <summary>
    /// Returns the projection set for a visible map, if one was sent in this snapshot.
    /// </summary>
    public SunlightProjectionSet? GetProjections(NetEntity map)
    {
        foreach (var set in Projections)
        {
            if (set.Map == map)
                return set;
        }

        return null;
    }
}

/// <summary>
/// A portion of the sunlight reaching one PVS region. Depth increases along the light direction.
/// The geometry is clipped to the receiver's world-space bounds.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SunlightRegion(NetEntity Map, Box2 Bounds, SunlightTrapezoid[] Trapezoids);

/// <summary>
/// A clipped lit strip. The start and end depths are specified at both transverse offsets.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SunlightTrapezoid(float MinOffset, float MaxOffset,
    float StartAtMin, float StartAtMax, float EndAtMin, float EndAtMax);

/// <summary>
/// The base mask excludes the listed moving grids, whose shadows are applied as projections.
/// The list is ordered so the renderer can avoid blending masks with incompatible baked geometry.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SunlightProjectionSet(NetEntity Map, NetEntity[] MovingGrids,
    SunlightProjectionGroup[] Groups, SunlightProjectionPolygon[] WorldPolygons, ulong LivePartition);

/// <summary>
/// Contours in grid space, with a fallback pose for clients that have yet to receive the grid.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SunlightProjectionGroup(NetEntity Grid, Vector2 Position, Angle Rotation, SunlightProjectionPolygon[] Polygons);

/// <summary>
/// Per-channel transmission. Opaque projections use black. A clipped glass projection retains
/// the original pane coordinates in light space so attenuation does not restart at the viewer's bounds.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SunlightProjectionPolygon(Vector2[] Points, Color Transmission, SunlightGlassBeam? GlassBeam = null);

[Serializable, NetSerializable]
public readonly record struct SunlightGlassBeam(float ExitDepth, float ExitOffset, float ExitSlope, float EndOffset,
    float StartChord, float EndChord)
{
    /// <summary>
    /// Returns the sunlight-space depth of the pane's exit surface at the given transverse offset.
    /// </summary>
    public float DepthAt(float offset) => ExitDepth + (offset - ExitOffset) * ExitSlope;
}
