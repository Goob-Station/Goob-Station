// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared.Light;

/// <summary>Coordinates image captures and profiler windows in the opt-in local sunlight lab.</summary>
[Serializable, NetSerializable]
public sealed class StationSunlightLabEvent(string label, bool capture, bool sweep = false, int profileAction = 0) : EntityEventArgs
{
    public readonly string Label = label;
    public readonly bool Capture = capture;
    public readonly bool Sweep = sweep;
    public readonly int ProfileAction = profileAction;
}
