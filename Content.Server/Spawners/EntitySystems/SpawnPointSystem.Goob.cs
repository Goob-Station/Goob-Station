using Content.Server.Spawners.Components;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.Spawners.EntitySystems;

public sealed partial class SpawnPointSystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private bool MatchesJob(SpawnPointComponent point, ProtoId<JobPrototype>? job)
    {
        if (job == null || point.Job == null || point.Job == job)
            return true;

        return _prototype.TryIndex(job, out var proto) && proto.SpawnPointJob == point.Job;
    }
}
