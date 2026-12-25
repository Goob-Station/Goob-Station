using Content.Goobstation.Shared.StationRadio.Components;
using Content.Goobstation.Shared.StationRadio.Events;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Audio.Systems;

namespace Content.Goobstation.Shared.StationRadio.Systems;

public sealed partial class StationRadioReceiverSystem : EntitySystem
{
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
    private void OnPowerChanged(Entity<StationRadioReceiverComponent> ent, ref PowerChangedEvent args)
    {
        ClearStaleSound(ent.Comp);
        if (ent.Comp.SoundEntity != null && args.Powered)
            _audio.SetGain(ent.Comp.SoundEntity, ent.Comp.Active ? ent.Comp.DefaultParams.Volume : 0f);
        else if(ent.Comp.SoundEntity != null)
            _audio.SetGain(ent.Comp.SoundEntity, 0);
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

    public void ClearStaleSound(StationRadioReceiverComponent comp)
    {
        if (comp.SoundEntity is { } sound && TerminatingOrDeleted(sound))
            comp.SoundEntity = null;
    }
}
