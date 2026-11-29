using Content.Goobstation.Shared.StationRadio.Components;
using Content.Goobstation.Shared.StationRadio.Events;
using Content.Shared.Destructible;
using Content.Shared.DeviceLinking;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Goobstation.Shared.StationRadio.Systems;

public sealed partial class VinylPlayerSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;

    [SubscribeLocalEvent]
    private void OnPowerChanged(EntityUid uid, VinylPlayerComponent comp, PowerChangedEvent args)
    {
        if (comp.SoundEntity != null && !args.Powered)
            comp.SoundEntity = _audio.Stop(comp.SoundEntity);

        if (!CheckForRadioRig(uid))
            return;

        StopBroadcast();
    }

    [SubscribeLocalEvent]
    private void OnDestruction(EntityUid uid, VinylPlayerComponent comp, DestructionEventArgs args)
    {
        if (!CheckForRadioRig(uid))
            return;

        StopBroadcast();
    }

    [SubscribeLocalEvent]
    private void OnVinylInserted(EntityUid uid, VinylPlayerComponent comp, EntInsertedIntoContainerMessage args)
    {
        if (!TryComp<VinylComponent>(args.Entity, out var vinylcomp) || !_power.IsPowered(uid))
            return;

        var audio = _audio.PlayPredicted(vinylcomp.Song, uid, uid, comp.DefaultParams);
        if (audio != null)
            comp.SoundEntity = audio.Value.Entity;

        if (!CheckForRadioRig(uid))
            return;

        // Used by VinylSummonRuleSystem
        var ev = new VinylInsertedEvent(args.Entity);
        RaiseLocalEvent(uid, ref ev);

        Broadcast(new StationRadioData(vinylcomp.Song, vinylcomp.Name, vinylcomp.Artist));
    }

    [SubscribeLocalEvent]
    private void OnVinylRemove(EntityUid uid, VinylPlayerComponent comp, EntRemovedFromContainerMessage args)
    {
        if (comp.SoundEntity != null)
            comp.SoundEntity = _audio.Stop(comp.SoundEntity);

        if (!CheckForRadioRig(uid))
            return;

        // Used by VinylSummonRuleSystem
        var ev = new VinylRemovedEvent(args.Entity);
        RaiseLocalEvent(uid, ref ev);

        StopBroadcast();
    }

    private void Broadcast(StationRadioData data)
    {
        var query = EntityQueryEnumerator<StationRadioReceiverComponent>();
        while (query.MoveNext(out var uid, out var radioComp))
        {
            if (radioComp.SoundEntity.HasValue)
                continue;

            var ev = new StationRadioMediaPlayAttemptEvent();
            RaiseLocalEvent(uid, ref ev);

            PlaySong((uid, radioComp), data, ev.Mute);
        }
    }

    private void PlaySong(Entity<StationRadioReceiverComponent> ent, StationRadioData data, bool mute)
    {
        ent.Comp.SoundEntity = _audio.PlayPredicted(data.Song, ent, ent, ent.Comp.DefaultParams)?.Entity;

        // Look at StationRadioReceiverSystem for why mute gets set to true.
        if (mute)
            _audio.SetGain(ent.Comp.SoundEntity, 0);

        ent.Comp.CurrentSongData = data;
        Dirty(ent);
    }

    private void StopBroadcast()
    {
        var query = EntityQueryEnumerator<StationRadioReceiverComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            var ev = new StationRadioMediaStoppedEvent();
            RaiseLocalEvent(uid, ref ev);
        }
    }

    private bool CheckForRadioRig(EntityUid uid)
    {
#if DEBUG
        // I don't want to make a radio setup every time I test ts
        return true;
#endif

        if (TryComp<DeviceLinkSourceComponent>(uid, out var source))
        {
            foreach (var linked in source.LinkedPorts.Keys)
            {
                if (HasComp<RadioRigComponent>(linked) && CheckForRadioServer(linked))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private bool CheckForRadioServer(EntityUid uid)
    {
        if (TryComp<DeviceLinkSinkComponent>(uid, out var source))
        {
            foreach (var linked in source.LinkedSources)
            {
                if (HasComp<StationRadioServerComponent>(linked))
                {
                    return true;
                }
            }
        }
        return false;
    }
}
