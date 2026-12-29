using System.Numerics;
using Content.Goobstation.Common.Emoting;
using Content.Shared._DV.Carrying;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Content.Shared.Mobs;
using Content.Shared.Movement.Events;
using Content.Shared.Standing;
using Content.Shared.Tag;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Emoting.Interactions.Leaning;

public sealed partial class WallLeanSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private RotateToFaceSystem _rotateToFace = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TagSystem _tag = default!;

    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private const float MaxLeanDistance = 1.3f;
    private const float MaxLeanReach = 2.2f;
    private const float WallHugDistance = 0.12f;

    private static readonly SpriteSpecifier LeanIcon =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Goobstation/Interface/Emotes/emote_menu.rsi"), "lean");

    [SubscribeLocalEvent]
    private void OnGetInteractions(GetEmoteInteractionsEvent args)
    {
        var user = args.User;
        var wall = args.Target;
        if (user == wall || !_tag.HasTag(wall, WallTag))
            return;

        if (TryComp<WallLeaningComponent>(user, out var leaning) && leaning.Wall == wall)
        {
            args.Interactions.Add(new EmoteInteraction
            {
                Id = "lean-stop",
                Name = Loc.GetString("wall-lean-stop"),
                Icon = LeanIcon,
                Priority = 5,
                Act = () => StopLeaning(user),
            });
            return;
        }

        if (!args.CanInteract || !CanLean(user, wall, out _, out _))
            return;

        args.Interactions.Add(new EmoteInteraction
        {
            Id = "lean",
            Name = Loc.GetString("wall-lean"),
            Icon = LeanIcon,
            Priority = 5,
            Act = () => TryLean(user, wall),
        });
    }

    private bool CanLeanBase(EntityUid user, EntityUid wall, out TransformComponent userXform, out TransformComponent wallXform)
    {
        userXform = Transform(user);
        wallXform = Transform(wall);
        return wallXform.Anchored
            && userXform.GridUid != null
            && userXform.GridUid == wallXform.GridUid
            && userXform.ParentUid == userXform.GridUid
            && !_standing.IsDown(user)
            && !(TryComp<BuckleComponent>(user, out var buckle) && buckle.Buckled)
            && !HasComp<BeingCarriedComponent>(user);
    }

    public bool CanLean(EntityUid user, EntityUid wall, out EntityCoordinates spot, out Vector2 worldDir)
    {
        spot = default;
        worldDir = Vector2.Zero;
        if (!CanLeanBase(user, wall, out var userXform, out var wallXform)
            || !TryComp<MapGridComponent>(wallXform.GridUid, out var grid))
            return false;

        var gridUid = wallXform.GridUid.Value;
        var fromWall = userXform.LocalPosition - wallXform.LocalPosition;
        if (fromWall.Length() > MaxLeanReach)
            return false;

        var cardinal = MathF.Abs(fromWall.X) >= MathF.Abs(fromWall.Y)
            ? new Vector2i(Math.Sign(fromWall.X), 0)
            : new Vector2i(0, Math.Sign(fromWall.Y));

        if (cardinal == Vector2i.Zero)
            return false;

        var spotTile = _map.TileIndicesFor(gridUid, grid, wallXform.Coordinates) + cardinal;
        if (!_map.TryGetTileRef(gridUid, grid, spotTile, out var tileRef)
            || tileRef.Tile.IsEmpty
            || _turf.IsTileBlocked(gridUid, spotTile, CollisionGroup.MobMask, grid))
            return false;

        var towardWall = -(Vector2) cardinal;
        spot = _map.GridTileToLocal(gridUid, grid, spotTile).Offset(towardWall * WallHugDistance);
        if (!_interaction.InRangeUnobstructed(user, spot, MaxLeanReach))
            return false;

        worldDir = _transform.GetWorldRotation(gridUid).RotateVec(towardWall);
        return true;
    }

    private bool IsStillLeaning(EntityUid user, EntityUid wall)
    {
        return CanLeanBase(user, wall, out var userXform, out var wallXform)
            && (wallXform.LocalPosition - userXform.LocalPosition).Length() <= MaxLeanDistance;
    }

    public bool TryLean(EntityUid user, EntityUid wall)
    {
        if (!CanLean(user, wall, out var spot, out var worldDir))
            return false;

        if (!Transform(user).Coordinates.TryDistance(EntityManager, spot, out var distance) || distance > 0.02f)
            _transform.SetCoordinates(user, spot);

        var leaning = EnsureComp<WallLeaningComponent>(user);
        leaning.Wall = wall;
        Dirty(user, leaning);

        _rotateToFace.TryFaceAngle(user, Angle.FromWorldVec(-worldDir));

        if (_net.IsServer)
        {
            _chat.TrySendInGameICMessage(user,
                Loc.GetString("wall-lean-emote", ("wall", wall)),
                InGameICChatType.Emote,
                ChatTransmitRange.Normal,
                ignoreActionBlocker: true);
        }

        return true;
    }

    public void StopLeaning(EntityUid user)
    {
        RemComp<WallLeaningComponent>(user);
    }

    [SubscribeLocalEvent]
    private void OnMoveInput(Entity<WallLeaningComponent> ent, ref MoveInputEvent args)
    {
        if (args.HasDirectionalMovement)
            StopLeaning(ent);
    }

    [SubscribeLocalEvent]
    private void OnDowned(Entity<WallLeaningComponent> ent, ref DownedEvent args)
    {
        StopLeaning(ent);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<WallLeaningComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            StopLeaning(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<WallLeaningComponent>();
        while (query.MoveNext(out var uid, out var leaning))
        {
            if (TerminatingOrDeleted(leaning.Wall) || !IsStillLeaning(uid, leaning.Wall))
                RemCompDeferred<WallLeaningComponent>(uid);
        }
    }
}
