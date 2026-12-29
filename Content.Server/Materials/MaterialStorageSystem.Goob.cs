namespace Content.Server.Materials;

public sealed partial class MaterialStorageSystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    private bool HasUiOpen(EntityUid player, EntityUid uid)
    {
        foreach (var (target, _) in _ui.GetActorUis(player))
        {
            if (target == uid)
                return true;
        }

        return false;
    }
}
