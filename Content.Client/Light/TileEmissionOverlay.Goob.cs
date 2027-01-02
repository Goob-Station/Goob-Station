namespace Content.Client.Light;

public sealed partial class TileEmissionOverlay
{
    private readonly IEntityManager _entManager;

    private bool AnyEmission(Box2Rotated bounds)
    {
        foreach (var grid in _grids)
        {
            _entities.Clear();
            _lookup.GetLocalEntitiesIntersecting(grid.Owner, _xformSystem.GetInvWorldMatrix(grid).TransformBox(bounds), _entities);
            if (_entities.Count > 0)
                return true;
        }

        return false;
    }
}
