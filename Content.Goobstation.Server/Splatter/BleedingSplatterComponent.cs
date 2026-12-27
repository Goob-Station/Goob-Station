using System.Numerics;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;

namespace Content.Goobstation.Server.Splatter;

[RegisterComponent]
public sealed partial class BleedingSplatterComponent : Component
{
    [ViewVariables]
    public FixedPoint2 LastReservoir;

    [ViewVariables]
    public TimeSpan LastBleedTick;

    [ViewVariables]
    public bool Initialized;

    [ViewVariables]
    public Vector2 LastHitDirection;

    [ViewVariables]
    public TimeSpan LastHitTime;

    [ViewVariables]
    public TimeSpan IdleSince;

    [ViewVariables]
    public TimeSpan NextSoak;
}

[RegisterComponent]
public sealed partial class BleedingLimbComponent : Component
{
    [ViewVariables]
    public TimeSpan Start;

    [ViewVariables]
    public TimeSpan End;

    [ViewVariables]
    public TimeSpan NextDrip;

    [ViewVariables]
    public Color Color;

    [ViewVariables]
    public Solution Blood = new();
}
