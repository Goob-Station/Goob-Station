// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Text;
using Content.Goobstation.Server.Contractor.Components;
using Content.Goobstation.Shared.ManifestListings;
using Content.Server.Roles;
using Content.Shared.Mind;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Server.Contractor.Systems;

/// <summary>
/// Gives out the contractor mind role and lists the completed contracts in the round summary.
/// </summary>
public sealed partial class ContractorRoleSystem : EntitySystem
{
    [Dependency] private RoleSystem _role = default!;

    private static readonly EntProtoId MindRole = "MindRoleSyndicateContractor";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MindComponent, PrependObjectivesSummaryTextEvent>(OnPrependSummary);
    }

    /// <summary>
    /// Makes a mind a contractor, unless it already is one.
    /// </summary>
    [PublicAPI]
    public void EnsureContractor(EntityUid mind)
    {
        if (!IsContractor(mind))
            _role.MindAddRole(mind, MindRole, silent: true);
    }

    /// <summary>
    /// Whether a mind already is a contractor.
    /// </summary>
    [PublicAPI]
    public bool IsContractor(EntityUid mind)
    {
        return _role.MindHasRole<ContractorRoleComponent>(mind);
    }

    /// <summary>
    /// Remembers a completed contract for the round summary.
    /// </summary>
    [PublicAPI]
    public void RecordExtraction(EntityUid mind, ContractorExtractionRecord record)
    {
        if (_role.MindHasRole<ContractorRoleComponent>(mind, out var role))
            role.Value.Comp2.Extractions.Add(record);
    }

    private void OnPrependSummary(Entity<MindComponent> ent, ref PrependObjectivesSummaryTextEvent args)
    {
        if (!_role.MindHasRole<ContractorRoleComponent>(ent.Owner, out var role))
            return;

        var extractions = role.Value.Comp2.Extractions;
        var text = new StringBuilder();
        text.AppendLine(Loc.GetString("contractor-round-end-header",
            ("count", extractions.Count),
            ("reward", extractions.Sum(e => e.Reward))));

        foreach (var extraction in extractions)
        {
            text.AppendLine(Loc.GetString(extraction.Dead ? "contractor-round-end-dead" : "contractor-round-end-alive",
                ("target", FormattedMessage.EscapeText(extraction.TargetName)),
                ("job", FormattedMessage.EscapeText(extraction.TargetJob)),
                ("reward", extraction.Reward)));
        }

        args.Text += text.ToString();
    }
}
