// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Contractor;

/// <summary>
/// Raised on a contractor hub when its owner finished sending the extraction signal.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ContractorExtractionDoAfterEvent : SimpleDoAfterEvent;
