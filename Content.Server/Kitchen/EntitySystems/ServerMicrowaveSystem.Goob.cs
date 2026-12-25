using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Kitchen.Components;

namespace Content.Server.Kitchen.EntitySystems;

public sealed partial class ServerMicrowaveSystem
{
    [Dependency] private SharedBodySystem _body = default!;

    private int GoobMicrowaveHeads(Entity<MicrowaveComponent> ent, EntityUid victim)
    {
        if (!TryComp<BodyComponent>(victim, out var body))
            return 0;

        var headCount = 0;
        foreach (var part in _body.GetBodyChildrenOfType(victim, BodyPartType.Head, body))
        {
            if (Container.Insert(part.Id, ent.Comp.Storage))
                headCount++;
        }

        return headCount;
    }
}
