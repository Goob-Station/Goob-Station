using Robust.Shared.Network;

namespace Content.Server.Players.JobWhitelist;

public sealed partial class JobWhitelistManager
{
    public bool HasRole(NetUserId player, string role)
    {
        return _whitelists.TryGetValue(player, out var roles) && roles.Contains(role);
    }
}
