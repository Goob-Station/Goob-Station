// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._Shitmed.Body.Organ;

[RegisterComponent]
public sealed partial class HeartComponent : Component
{
    [DataField]
    public bool HasPulse = true;

    [DataField]
    public float RestingRate = 75f;

    [DataField]
    public float DangerRate = 180f;

    [DataField]
    public float StopRate = 280f;

    [DataField]
    public float RunawayPerSecond = 3.3f;
}
