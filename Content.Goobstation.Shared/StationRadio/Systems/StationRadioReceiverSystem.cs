using Content.Goobstation.Shared.StationRadio.Components;
using Content.Goobstation.Shared.StationRadio.Events;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.StationRadio.Systems;

public sealed partial class StationRadioReceiverSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;

    [SubscribeLocalEvent]
    private void OnExamine(Entity<StationRadioReceiverComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.CurrentSongData is not {} data)
            return;

        var text = Loc.GetString("radio-now-playing", ("Song", data.SongName), ("Artist", data.Artist));

        args.PushMarkup(text);
    }

    [SubscribeLocalEvent]
    private void OnPowerChanged(EntityUid uid, StationRadioReceiverComponent comp, PowerChangedEvent args)
    {
        ClearStaleSound(comp);
        if (comp.SoundEntity != null && args.Powered)
            _audio.SetGain(comp.SoundEntity, comp.Active ? comp.DefaultParams.Volume : 0f);
        else if(comp.SoundEntity != null)
            _audio.SetGain(comp.SoundEntity, 0);
    }

    [SubscribeLocalEvent]
    private void OnRadioToggle(EntityUid uid, StationRadioReceiverComponent comp, ActivateInWorldEvent args)
    {
        if (!_net.IsServer)
            return;

        comp.Active = !comp.Active;
        ClearStaleSound(comp);
        if (comp.SoundEntity != null && _power.IsPowered(uid))
            _audio.SetGain(comp.SoundEntity, comp.Active ? comp.DefaultParams.Volume : 0f);
    }

    [SubscribeLocalEvent]
    private void OnMediaPlayAttempt(Entity<StationRadioReceiverComponent> ent, ref StationRadioMediaPlayAttemptEvent args)
    {
        if (!_power.IsPowered(ent.Owner))
        {
            args.Mute = true;
            return;
        }

        args.Mute = !ent.Comp.Active;
    }


    [SubscribeLocalEvent]
    private void OnMediaStopped(Entity<StationRadioReceiverComponent> ent, ref StationRadioMediaStoppedEvent args)
    {
        ClearStaleSound(ent);
        if (ent.Comp.SoundEntity == null)
            return;

        ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);
        ent.Comp.CurrentSongData = null;

        Dirty(ent);
    }

    private void ClearStaleSound(StationRadioReceiverComponent comp)
    {
        if (comp.SoundEntity is { } sound && TerminatingOrDeleted(sound))
            comp.SoundEntity = null;
    }
}
