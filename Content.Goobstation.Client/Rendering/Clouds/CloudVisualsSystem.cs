using Content.Goobstation.Shared.Rendering;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Smoking;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed partial class CloudVisualsSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public readonly CloudLayer Foam = new("ChemicalFoam", 0.35f, 0.7f);
    public readonly CloudLayer Bubbles = new("ChemicalBubbles", 0.35f, 0.7f);

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new CloudOverlay(this));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<CloudOverlay>();
        Foam.Dispose();
        Bubbles.Dispose();
        DisposeSmoke();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        Foam.BeginFrame();
        Bubbles.BeginFrame();
        foreach (var smoke in Smoke.Values)
        {
            smoke.Simulation.BeginFrame();
        }

        var query = EntityQueryEnumerator<CloudVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var cloud, out var xform))
        {
            if (xform.GridUid is not { } grid || !TryComp(grid, out MapGridComponent? gridComp))
                continue;

            var color = cloud.Color;
            if (_appearance.TryGetData<Color>(uid, SmokeVisuals.Color, out var reagentColor))
                color = reagentColor.WithAlpha(1f);

            var tile = _map.LocalToTile(grid, gridComp, xform.Coordinates);
            switch (GetKind((uid, cloud)))
            {
                case CloudKind.Foam:
                    Foam.Mark(grid, tile, cloud.Density, color);
                    break;
                case CloudKind.Bubbles:
                    Bubbles.Mark(grid, tile, cloud.Density, color);
                    break;
                default:
                    MarkSmoke(grid, tile, cloud.Density, color);
                    break;
            }
        }

        Foam.Step(frameTime);
        Bubbles.Step(frameTime);
        UpdateSmoke(frameTime);
    }

    private CloudKind GetKind(Entity<CloudVisualsComponent> ent)
    {
        if (ent.Comp.ReagentKinds.Count > 0
            && _solution.TryGetSolution(ent.Owner, SmokeComponent.SolutionName, out _, out var solution)
            && solution.GetPrimaryReagentId() is { } reagent
            && ent.Comp.ReagentKinds.TryGetValue(reagent.Prototype, out var kind))
            return kind;

        return ent.Comp.Kind;
    }
}
