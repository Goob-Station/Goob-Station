using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Goobstation.Client.PAI;

public sealed class PaiProjectionVisuals(ShaderInstance hologram, ShaderInstance cone, ShaderInstance spot)
{
    public readonly ShaderInstance Hologram = hologram;
    public readonly ShaderInstance Cone = cone;
    public readonly ShaderInstance Spot = spot;

    public MapId MapId;
    public Vector2 From;
    public Vector2 Upper;
    public Vector2 Lower;
    public float Clearance;
    public bool HasBeam;
    public Color Color;
    public float Reach;
    public float Strain;
    public float Glitch;
    public bool Visible;
    public bool Resting;
    public bool Contained;
    public TimeSpan CollapseStart;
    public float CollapseReach;

    public void Dispose()
    {
        Hologram.Dispose();
        Cone.Dispose();
        Spot.Dispose();
    }
}
