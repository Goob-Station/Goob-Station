// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Shared.Power.PTL;
using Robust.Client.GameObjects;

namespace Content.Goobstation.Client.Power.PTL;

public sealed partial class PTLVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PTLVisualsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PTLComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnStartup(Entity<PTLVisualsComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<PTLComponent>(ent, out var ptl))
            UpdateVisuals(ent, ptl);
    }

    private void OnHandleState(Entity<PTLComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<PTLVisualsComponent>(ent, out var visuals))
            UpdateVisuals((ent, visuals), ent.Comp);
    }

    private void UpdateVisuals(Entity<PTLVisualsComponent> ent, PTLComponent ptl)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var spriteEnt = (ent.Owner, sprite);
        var level = Math.Clamp(ptl.ChargeLevel, 0, ent.Comp.MaxChargeStates);

        _sprite.LayerSetVisible(spriteEnt, PTLVisualLayers.Unpowered, level == 0);
        _sprite.LayerSetVisible(spriteEnt, PTLVisualLayers.DrawLight, level > 0 && ptl.InputActive);
        _sprite.LayerSetVisible(spriteEnt, PTLVisualLayers.EnabledLight, level > 0 && ptl.InputEnabled);
        _sprite.LayerSetVisible(spriteEnt, PTLVisualLayers.Firing, ptl.Firing);
        _sprite.LayerSetVisible(spriteEnt, PTLVisualLayers.Charge, level > 0);

        if (level > 0)
            _sprite.LayerSetRsiState(spriteEnt, PTLVisualLayers.Charge, $"{ent.Comp.ChargePrefix}{level}");
    }
}

public enum PTLVisualLayers : byte
{
    Base,
    Unpowered,
    DrawLight,
    EnabledLight,
    Firing,
    Charge,
}
