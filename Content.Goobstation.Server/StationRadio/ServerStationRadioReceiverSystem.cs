using Content.Goobstation.Shared.StationRadio.Components;
using Content.Goobstation.Shared.StationRadio.Systems;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Server.StationRadio;

public sealed partial class ServerStationRadioReceiverSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StationRadioReceiverSystem _radioReciever = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private RadioDeviceSystem _radio = default!;

    [SubscribeLocalEvent]
    private void OnVolumeChanged(Entity<StationRadioReceiverComponent> ent, ref StationRadioVolumeChangedMessage args)
    {
        if (!ent.Comp.Active)
            return;

        if (ent.Comp.SoundEntity != null && _power.IsPowered(ent.Owner))
            _audio.SetGain(ent.Comp.SoundEntity, args.Value);

        ent.Comp.CurrentGain = args.Value;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnPowerToggle(Entity<StationRadioReceiverComponent> ent, ref StationRadioPowerPressedMessage args)
    {
        ent.Comp.Active = !ent.Comp.Active;
        _radio.ToggleRadioSpeaker(ent.Owner, ent.Owner);
        _radioReciever.ClearStaleSound(ent.Comp);
        if (ent.Comp.SoundEntity != null && _power.IsPowered(ent.Owner))
            _audio.SetGain(ent.Comp.SoundEntity, ent.Comp.Active ? ent.Comp.DefaultParams.Volume : 0f);

        Dirty(ent);
    }
}
