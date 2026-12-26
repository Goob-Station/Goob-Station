// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Goobstation.Server.Contractor;

/// <summary>
/// A message shown to a prisoner some time after they arrive in the Syndicate jail.
/// </summary>
[DataDefinition]
public sealed partial class ContractorJailMessage
{
    /// <summary>
    /// Time since the arrival.
    /// </summary>
    [DataField(required: true)]
    public TimeSpan Delay;

    /// <summary>
    /// Text of the message.
    /// </summary>
    [DataField(required: true)]
    public LocId Text;
}
