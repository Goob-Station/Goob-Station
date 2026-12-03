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
    private void OnPowerChanged(Entity<VinylPlayerComponent> ent, ref PowerChangedEvent args)
    {
        if (ent.Comp.SoundEntity != null && !args.Powered)
            ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);

        if (!CheckForRadioConnection(ent.Owner))
            return;

        StopBroadcast();
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<VinylPlayerComponent> ent, ref DestructionEventArgs args)
    {
        if (!CheckForRadioConnection(ent.Owner))
            return;

        StopBroadcast();
    }

    [SubscribeLocalEvent]
    private void OnVinylInserted(Entity<VinylPlayerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!TryComp<VinylComponent>(args.Entity, out var vinylcomp) || !_power.IsPowered(ent.Owner))
            return;

        var audio = _audio.PlayPredicted(vinylcomp.Song, ent.Owner, ent.Owner, vinylcomp.DefaultParams);
        if (audio != null)
            ent.Comp.SoundEntity = audio.Value.Entity;

        if (!CheckForRadioConnection(ent.Owner))
            return;

        var resolved = _audio.ResolveSound(vinylcomp.Song);
        var length = _audio.GetAudioLength(resolved);

        // Used by VinylSummonRuleSystem
        var ev = new VinylInsertedEvent(args.Entity);
        RaiseLocalEvent(ent.Owner, ref ev);

        Broadcast(new StationRadioData(vinylcomp.Song, vinylcomp.Name, vinylcomp.Artist, length, vinylcomp.DefaultParams));
    }

    [SubscribeLocalEvent]
    private void OnVinylRemove(Entity<VinylPlayerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (ent.Comp.SoundEntity != null)
            ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);

        if (!CheckForRadioConnection(ent.Owner))
            return;

        // Used by VinylSummonRuleSystem
        var ev = new VinylRemovedEvent(args.Entity);
        RaiseLocalEvent(ent.Owner, ref ev);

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

    public bool CheckForRadioConnection(EntityUid uid)
    {
#if DEBUG
        // I don't want to make a radio setup every time I test ts
        return true;
#endif

        if (!TryComp<DeviceLinkSourceComponent>(uid, out var source))
            return false;

        foreach (var linkedRig in source.LinkedPorts.Keys)
        {
            // Check if the radio rig is connected.
            if (!HasComp<RadioRigComponent>(linkedRig)
                || !TryComp<DeviceLinkSinkComponent>(linkedRig, out var sink))
                continue;

            // Check if the radio server is connected.
            foreach (var linkedServer in sink.LinkedSources)
            {
                if (!TryComp<StationRadioServerComponent>(linkedServer, out var _)
                    || !_power.IsPowered(linkedServer))
                    continue;

                return true;
            }
        }

        return false;
    }
}
