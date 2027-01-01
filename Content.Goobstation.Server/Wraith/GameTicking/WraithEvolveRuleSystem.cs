using Content.Goobstation.Shared.Wraith.GameTicking.Components;
using Robust.Shared.Prototypes;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;

namespace Content.Goobstation.Server.Wraith.GameTicking;

public sealed partial class WraithEvolveRuleSystem : GameRuleSystem<WraithEvolveRuleComponent>
{
    private static readonly EntProtoId ERTChaplainEvent = "SpawnERTChaplain";

    public void SpawnERTChaplain()
    {
        GameTicker.StartGameRule(ERTChaplainEvent);
    }
}
