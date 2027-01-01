// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using Content.Goobstation.Shared.IoC;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Entry;

public sealed partial class EntryPoint : GameShared
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ResPath PartialDirectory = new("/Prototypes/_Goobstation/Partials/");

    public override void PreInit()
    {
        IoCManager.InjectDependencies(this);
        SharedGoobContentIoC.Register();
    }

    public override void Init()
    {
        _prototype.PartialDirectory(PartialDirectory, 0);
    }
}