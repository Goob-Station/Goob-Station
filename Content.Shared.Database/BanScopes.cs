namespace Content.Shared.Database;

public enum BanScopeType : byte
{
    Server,
    Tag,
}

[Serializable]
public record struct BanScopeDef(BanScopeType Type, string Value)
{
    public static string Format(IEnumerable<BanScopeDef> scopes)
    {
        return string.Join(", ", scopes.Select(s => s.Value));
    }
}
