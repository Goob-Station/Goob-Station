using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Silicon.Bots;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Systems;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks.Operators.Specific;
using Content.Shared.Atmos.Components;
using Content.Shared.Audio;
using Content.Shared.Chat;
using Content.Shared.Emag.Systems;
using Content.Shared.Inventory;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Silicon.Bots;

public sealed partial class HygienebotSystem : SharedHygienebotSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private SharedCreamPieSystem _creamPie = default!;
    [Dependency] private StainSystem _stains = default!;

    private const string TargetKey = "Target";
    private const string WashDoneKey = "WashDone";

    private readonly HashSet<EntityUid> _nearby = new();

    [SubscribeLocalEvent]
    private void OnHtnEvent(Entity<HygienebotComponent> ent, ref HTNRaisedEvent args)
    {
        if (args.Target is not { } target)
            return;

        switch (args.Args)
        {
            case HygienebotTargetFoundEvent:
                OnTargetFound(ent, target);
                break;
            case HygienebotChaseEvent:
                OnChase(ent);
                break;
            case HygienebotWashEvent:
                OnWash(ent, target);
                break;
        }
    }

    private void OnTargetFound(Entity<HygienebotComponent> ent, EntityUid target)
    {
        var now = _timing.CurTime;
        if (Emag.CheckFlag(ent, EmagType.Interaction))
            EnsureComp<RecentlyWashedByHygienebotComponent>(target).ExpiresAt = now + ent.Comp.EmaggedIgnoreDuration;

        var known = ent.Comp.Target == target && now < ent.Comp.LastFound + ent.Comp.FoundCooldown;
        ent.Comp.LastFound = now;
        if (known)
            return;

        ent.Comp.Target = target;
        ent.Comp.Frustration = 0;
        Say(ent, ent.Comp.FoundLines);
    }

    private void OnChase(Entity<HygienebotComponent> ent)
    {
        ent.Comp.Frustration = Math.Min(ent.Comp.Frustration + 1, ent.Comp.FrustrationLimit);
        if (ent.Comp.Frustration >= ent.Comp.AngerThreshold)
            Say(ent, ent.Comp.ThreatLines);
    }

    private void OnWash(Entity<HygienebotComponent> ent, EntityUid target)
    {
        var emagged = Emag.CheckFlag(ent, EmagType.Interaction);
        KeepSpraying(ent, emagged);

        if (emagged)
        {
            Burn(ent, target);
            SprayArea(ent, target, true);
            Finish(ent);
            return;
        }

        _stains.WashPersonVolume(target, ent.Comp.WashRate);
        Soak(target);
        SprayArea(ent, target, false);

        if (_stains.HasBloodOnPerson(target))
            return;

        _stains.CleanForensics(target, false, false, false, true);
        Finish(ent);
    }

    private void Finish(Entity<HygienebotComponent> ent)
    {
        if (ent.Comp.Frustration > ent.Comp.AngerThreshold)
            Say(ent, ent.Comp.DoneLines);

        ent.Comp.Frustration = 0;
        ent.Comp.Target = null;

        if (!TryComp<HTNComponent>(ent, out var htn))
            return;

        htn.Blackboard.SetValue(WashDoneKey, true);
        htn.Blackboard.Remove<EntityUid>(TargetKey);
    }

    private void KeepSpraying(Entity<HygienebotComponent> ent, bool emagged)
    {
        var spray = emagged ? HygienebotSpray.Fire : HygienebotSpray.Water;
        ent.Comp.SprayEnd = _timing.CurTime + ent.Comp.SprayLinger;
        if (ent.Comp.Spray == spray)
            return;

        SetSpray(ent, spray);
        Audio.PlayPvs(emagged ? ent.Comp.BurnSound : ent.Comp.WashStartSound, ent);
    }

    private void StopSpraying(Entity<HygienebotComponent> ent)
    {
        if (ent.Comp.Spray == HygienebotSpray.Water)
            Audio.PlayPvs(ent.Comp.WashEndSound, ent);

        ent.Comp.SprayEnd = null;
        SetSpray(ent, HygienebotSpray.None);
    }

    private void SetSpray(Entity<HygienebotComponent> ent, HygienebotSpray spray)
    {
        ent.Comp.Spray = spray;
        _appearance.SetData(ent, HygienebotVisuals.Spray, spray);
        _ambient.SetAmbience(ent, spray == HygienebotSpray.Water);
    }

    private void SprayArea(Entity<HygienebotComponent> ent, EntityUid target, bool emagged)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.WashRadius, _nearby, LookupFlags.Dynamic | LookupFlags.Sundries);
        foreach (var uid in _nearby)
        {
            if (uid == ent.Owner || uid == target || _container.IsEntityInContainer(uid))
                continue;

            if (emagged)
            {
                Burn(ent, uid);
                continue;
            }

            if (HasComp<InventoryComponent>(uid))
                _stains.WashPersonVolume(uid, ent.Comp.WashRate);
            else
                _stains.WashVolume(uid, ent.Comp.WashRate);

            Soak(uid);
        }
    }

    private void Say(EntityUid uid, List<BotVoiceLine> lines)
    {
        if (lines.Count == 0)
            return;

        var line = _random.Pick(lines);
        _chat.TrySendInGameICMessage(uid, Loc.GetString(line.Line), InGameICChatType.Speak, false, true);

        if (line.Sound != null)
            Audio.PlayPvs(line.Sound, uid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<HygienebotComponent>();
        while (query.MoveNext(out var uid, out var bot))
        {
            if (bot.SprayEnd is not { } end || now < end)
                continue;

            StopSpraying((uid, bot));
        }

        var washed = EntityQueryEnumerator<RecentlyWashedByHygienebotComponent>();
        while (washed.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.ExpiresAt)
                RemCompDeferred<RecentlyWashedByHygienebotComponent>(uid);
        }
    }

    private void Soak(EntityUid uid)
    {
        if (TryComp<FlammableComponent>(uid, out var flammable) && flammable.OnFire)
            _flammable.Extinguish(uid, flammable);

        if (TryComp<CreamPiedComponent>(uid, out var creamPied) && creamPied.CreamPied)
            _creamPie.SetCreamPied(uid, creamPied, false);
    }

    private void Burn(Entity<HygienebotComponent> ent, EntityUid uid)
    {
        if (TryComp<FlammableComponent>(uid, out var flammable))
            _flammable.AdjustFireStacks(uid, ent.Comp.IgniteStacks, flammable, true);
    }
}
