// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Body.Systems;
using Content.Shared.CCVar;
using Content.Shared._EinsteinEngines.Contests;
using Content.Shared._EinsteinEngines.HeightAdjust;
using Robust.Shared.Configuration;

namespace Content.Server._EinsteinEngines.HeightAdjust;

public sealed class BloodstreamAdjustSystem : EntitySystem
{
    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly ContestsSystem _contests = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<BloodstreamAffectedByMassComponent, MapInitEvent>((uid, comp, _) => TryAdjustBloodstream((uid, comp)));
        SubscribeLocalEvent<BloodstreamAffectedByMassComponent, HeightAdjustedEvent>((uid, comp, _) => TryAdjustBloodstream((uid, comp)));
    }

    /// <summary>
    ///     Adjusts the bloodstream of the specified entity based on the settings provided by the component.
    /// </summary>
    public bool TryAdjustBloodstream(Entity<BloodstreamAffectedByMassComponent> ent)
    {
        if (!_config.GetCVar(CCVars.HeightAdjustModifiesBloodstream))
            return false;

        var factor = MathF.Pow(_contests.MassContest(ent, bypassClamp: true, rangeFactor: 4f), ent.Comp.Power);
        return _bloodstream.SetVolumeScale(ent.Owner, Math.Clamp(factor, ent.Comp.Min, ent.Comp.Max));
    }
}
