using System.Linq;
using System.Numerics;
using Content.Client.Clothing;
using Content.Client.Items.Systems;
using Content.Goobstation.Shared.Stains;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Content.Shared.Humanoid;
using Content.Shared.Item;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.Stains;

public sealed partial class StainVisualsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPointLightSystem _light = default!;

    private const float MinIntensity = 0.008f;
    private const string ColorParameter = "stainColor";
    private const string SeedParameter = "stainSeed";
    private const string SizeParameter = "stainSize";
    private const string GrainParameter = "stainGrain";
    private const string DisplacedParameter = "displaced";
    private const string TurnParameter = "stainTurn";
    private const float QuarterTurn = 0.25f;

    private static readonly ProtoId<ShaderPrototype> DisplacedDraw = "DisplacedDraw";
    private static readonly Color UvColor = Color.FromHex("#9CF4FF");

    private static readonly TimeSpan SyncInterval = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan RevealInterval = TimeSpan.FromSeconds(0.15);

    private static readonly HumanoidVisualLayers[] SkinLayers =
    {
        HumanoidVisualLayers.Chest,
        HumanoidVisualLayers.Groin,
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LArm,
        HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LHand,
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.LFoot,
    };

    private static readonly StainFit BodyFit = new(0.85f, 1f);
    private static readonly StainFit SkinFit = new(0.75f, 1f);
    private static readonly StainFit ItemFit = new(0.6f, 0.75f);
    private static readonly StainFit SmallFit = new(0.5f, 0.5f);

    private static readonly HashSet<string> BodySlots = new() { "outerClothing", "jumpsuit", "back", "suitstorage" };

    private static readonly LayerKind Stain = new("Stain", "stain");
    private static readonly LayerKind Uv = new("StainUV", "uv");
    private static readonly LayerKind[] Kinds = { Stain, Uv };

    private readonly HashSet<EntityUid> _revealed = new();
    private readonly HashSet<EntityUid> _revealScratch = new();
    private readonly List<EntityUid> _revealChanged = new();
    private readonly List<(MapCoordinates Position, Vector2 Facing, UvLightComponent Light)> _lights = new();
    private readonly HashSet<int> _stainIndices = new();
    private readonly List<(string, PrototypeLayerData)> _layerScratch = new();
    private readonly Dictionary<EntityUid, StainedSprite> _stained = new();
    private readonly List<EntityUid> _staleStained = new();
    private TimeSpan _nextSync;
    private TimeSpan _nextReveal;

    private readonly record struct StainFit(float Grain, float Curve);

    private readonly record struct StainFacing(RsiDirection Cardinal, RsiDirection Diagonal);

    private sealed class StainedSprite
    {
        public readonly Dictionary<string, ShaderInstance> Instances = new();
        public StainFacing Facing;
    }

    private sealed class LayerKind(string shader, string prefix)
    {
        public readonly ProtoId<ShaderPrototype> Shader = shader;
        public readonly string Prefix = prefix;
        public readonly string Suffix = $"-{prefix}";
        public readonly string[] SkinKeys = SkinLayers.Select(layer => $"{prefix}-skin-{layer}").ToArray();
        public readonly List<string> ItemKeys = new();

        public string ItemKey(int index)
        {
            while (ItemKeys.Count <= index)
            {
                ItemKeys.Add($"{Prefix}-{ItemKeys.Count}");
            }

            return ItemKeys[index];
        }
    }

    public override void Initialize()
    {
        base.Initialize();
        UpdatesAfter.Add(typeof(TransformSystem));
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<StainableComponent> ent, ref ComponentStartup args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<StainableComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<StainableComponent> ent, ref ComponentShutdown args)
    {
        _revealed.Remove(ent);
        if (TerminatingOrDeleted(ent))
            return;

        foreach (var kind in Kinds)
        {
            RemoveLayers(ent, kind);
        }

        _item.VisualsChanged(ent);
    }

    [SubscribeLocalEvent]
    private void OnEquipmentVisualsUpdated(Entity<StainableComponent> ent, ref EquipmentVisualsUpdatedEvent args)
    {
        ApplyWorn(args.Equipee, ent, args.RevealedLayers, BodySlots.Contains(args.Slot) ? BodyFit : SmallFit);
    }

    [SubscribeLocalEvent]
    private void OnHeldVisualsUpdated(Entity<StainableComponent> ent, ref HeldVisualsUpdatedEvent args)
    {
        ApplyWorn(args.User, ent, args.RevealedLayers, ItemFit);
    }

    [SubscribeLocalEvent(after: new[] { typeof(ClientClothingSystem) })]
    private void OnEquipmentVisuals(Entity<StainableComponent> ent, ref GetEquipmentVisualsEvent args)
    {
        AddLayers(args.Layers, ent);
    }

    [SubscribeLocalEvent(after: new[] { typeof(ItemSystem) })]
    private void OnInhandVisuals(Entity<StainableComponent> ent, ref GetInhandVisualsEvent args)
    {
        AddLayers(args.Layers, ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        UpdateFacing();

        var now = _timing.RealTime;
        if (now >= _nextReveal)
        {
            _nextReveal = now + RevealInterval;
            UpdateReveal();
        }

        if (now < _nextSync)
            return;

        _nextSync = now + SyncInterval;

        var query = EntityQueryEnumerator<StainableComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var stain, out var sprite))
        {
            if (!sprite.Visible || (stain.Intensity < MinIntensity && !_revealed.Contains(uid)))
                continue;

            SyncLayers((uid, stain, sprite));
        }

        _staleStained.Clear();
        foreach (var uid in _stained.Keys)
        {
            if (TerminatingOrDeleted(uid))
                _staleStained.Add(uid);
        }

        foreach (var uid in _staleStained)
        {
            _stained.Remove(uid);
        }
    }

    private void UpdateFacing()
    {
        foreach (var (uid, stained) in _stained)
        {
            if (!TryComp<SpriteComponent>(uid, out var sprite) || !sprite.Visible || sprite.ContainerOccluded)
                continue;

            var facing = GetFacing((uid, sprite));
            if (stained.Facing == facing)
                continue;

            stained.Facing = facing;
            foreach (var (key, instance) in stained.Instances)
            {
                if (_sprite.LayerMapTryGet((uid, sprite), key, out var index, false)
                    && sprite[index] is SpriteComponent.Layer layer)
                    instance.SetParameter(TurnParameter, GetTurn(layer, facing));
            }
        }
    }

    private StainFacing GetFacing(Entity<SpriteComponent> ent)
    {
        if (ent.Comp.EnableDirectionOverride)
        {
            var direction = ent.Comp.DirectionOverride;
            return new StainFacing(direction.Convert(RsiDirectionType.Dir4), direction.Convert(RsiDirectionType.Dir8));
        }

        var angle = (_transform.GetWorldRotation(ent) + _eye.CurrentEye.Rotation).Reduced().FlipPositive();
        return new StainFacing(
            SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle),
            SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir8, angle));
    }

    private static float GetTurn(SpriteComponent.Layer layer, StainFacing facing)
    {
        if (layer.ActualRsi is not { } rsi || !rsi.TryGetState(layer.State, out var state))
            return 0f;

        var direction = state.RsiDirections switch
        {
            RsiDirectionType.Dir4 => facing.Cardinal,
            RsiDirectionType.Dir8 => facing.Diagonal,
            _ => RsiDirection.South,
        };

        var turns = direction.OffsetRsiDir(layer.DirOffset) switch
        {
            RsiDirection.SouthEast => -0.5f,
            RsiDirection.East => -1f,
            RsiDirection.NorthEast => -1.5f,
            RsiDirection.North => -2f,
            RsiDirection.NorthWest => 1.5f,
            RsiDirection.West => 1f,
            RsiDirection.SouthWest => 0.5f,
            _ => 0f,
        };

        return MathF.Round(turns * rsi.Size.X * QuarterTurn);
    }

    private void UpdateReveal()
    {
        _lights.Clear();
        var lights = EntityQueryEnumerator<UvLightComponent, TransformComponent>();
        while (lights.MoveNext(out var uid, out var uv, out var xform))
        {
            if (!_light.TryGetLight(uid, out var light) || !light.Enabled)
                continue;

            _lights.Add((_transform.GetMapCoordinates(xform), _transform.GetWorldRotation(xform).ToWorldVec(), uv));
        }

        _revealScratch.Clear();
        if (_lights.Count > 0)
        {
            var query = EntityQueryEnumerator<StainableComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var stain, out var xform))
            {
                if (Glow(stain) < MinIntensity)
                    continue;

                var position = _transform.GetMapCoordinates(xform);
                foreach (var (origin, facing, uv) in _lights)
                {
                    if (!UvBeam.Contains(origin, facing, uv, position))
                        continue;

                    _revealScratch.Add(uid);
                    break;
                }
            }
        }

        _revealChanged.Clear();
        foreach (var uid in _revealed)
        {
            if (!_revealScratch.Contains(uid))
                _revealChanged.Add(uid);
        }

        foreach (var uid in _revealScratch)
        {
            if (!_revealed.Contains(uid))
                _revealChanged.Add(uid);
        }

        _revealed.Clear();
        _revealed.UnionWith(_revealScratch);

        foreach (var uid in _revealChanged)
        {
            if (TryComp<StainableComponent>(uid, out var stain))
                Refresh((uid, stain));
        }
    }

    private void Refresh(Entity<StainableComponent> ent)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            SyncLayers((ent, ent.Comp, sprite));

        _item.VisualsChanged(ent);
    }

    private bool Active(LayerKind kind, EntityUid uid, StainableComponent stain)
    {
        return kind == Stain
            ? stain.Intensity >= MinIntensity
            : _revealed.Contains(uid) && Glow(stain) >= MinIntensity;
    }

    private static float Glow(StainableComponent stain)
    {
        return Math.Clamp(stain.Blood + stain.Residue, 0f, 1f);
    }

    private static Color KindColor(LayerKind kind, StainableComponent stain)
    {
        return kind == Stain
            ? stain.Color.WithAlpha(Math.Clamp(stain.Intensity, 0f, 1f))
            : UvColor.WithAlpha(Glow(stain));
    }

    private void AddLayers(List<(string, PrototypeLayerData)> layers, Entity<StainableComponent> ent)
    {
        var stain = Active(Stain, ent, ent.Comp);
        var uv = Active(Uv, ent, ent.Comp);
        if (!stain && !uv || layers.Count == 0)
            return;

        _layerScratch.Clear();
        _layerScratch.AddRange(layers);
        layers.Clear();

        foreach (var (key, data) in _layerScratch)
        {
            layers.Add((key, data));
            if (data.Shader != null)
                continue;

            if (stain)
                layers.Add(($"{key}{Stain.Suffix}", CopyLayer(data, Stain)));

            if (uv)
                layers.Add(($"{key}{Uv.Suffix}", CopyLayer(data, Uv)));
        }
    }

    private static PrototypeLayerData CopyLayer(PrototypeLayerData data, LayerKind kind)
    {
        return new PrototypeLayerData
        {
            RsiPath = data.RsiPath,
            State = data.State,
            TexturePath = data.TexturePath,
            Scale = data.Scale,
            Rotation = data.Rotation,
            Offset = data.Offset,
            Visible = data.Visible,
            Shader = kind.Shader,
            Color = data.Color,
            RenderingStrategy = data.RenderingStrategy,
        };
    }

    private void SyncLayers(Entity<StainableComponent, SpriteComponent> ent)
    {
        foreach (var kind in Kinds)
        {
            if (!Active(kind, ent, ent.Comp1))
            {
                RemoveLayers((ent, ent.Comp1), kind);
                continue;
            }

            if (HasComp<HumanoidAppearanceComponent>(ent))
                SyncSkin(ent, kind);
            else
                SyncItem(ent, kind);
        }
    }

    private void SyncItem(Entity<StainableComponent, SpriteComponent> ent, LayerKind kind)
    {
        var spriteEnt = (ent.Owner, ent.Comp2);

        _stainIndices.Clear();
        foreach (var other in Kinds)
        {
            foreach (var key in other.ItemKeys)
            {
                if (_sprite.LayerMapTryGet(spriteEnt, key, out var index, false))
                    _stainIndices.Add(index);
            }
        }

        var count = ent.Comp2.AllLayers.Count();
        var ordinal = 0;
        for (var i = 0; i < count; i++)
        {
            if (_stainIndices.Contains(i) || ent.Comp2[i] is not SpriteComponent.Layer layer)
                continue;

            SetLayer(ent, kind, kind.ItemKey(ordinal++), layer, null, ItemFit);
        }

        for (var i = ordinal; i < kind.ItemKeys.Count; i++)
        {
            _sprite.RemoveLayer(spriteEnt, kind.ItemKeys[i], false);
        }
    }

    private void SyncSkin(Entity<StainableComponent, SpriteComponent> ent, LayerKind kind)
    {
        var spriteEnt = (ent.Owner, ent.Comp2);
        for (var i = 0; i < SkinLayers.Length; i++)
        {
            if (!_sprite.LayerMapTryGet(spriteEnt, SkinLayers[i], out var index, false)
                || ent.Comp2[index] is not SpriteComponent.Layer layer)
            {
                _sprite.RemoveLayer(spriteEnt, kind.SkinKeys[i], false);
                continue;
            }

            SetLayer(ent, kind, kind.SkinKeys[i], layer, index + 1, SkinFit);
        }
    }

    private void SetLayer(
        Entity<StainableComponent, SpriteComponent> ent,
        LayerKind kind,
        string key,
        SpriteComponent.Layer source,
        int? insertAt,
        StainFit fit)
    {
        var spriteEnt = (ent.Owner, ent.Comp2);
        if (source.ActualRsi is not { } rsi || !source.Visible || source.ShaderPrototype != null)
        {
            if (_sprite.LayerMapTryGet(spriteEnt, key, out var hidden, false))
                _sprite.LayerSetVisible(spriteEnt, hidden, false);
            return;
        }

        if (!_sprite.LayerMapTryGet(spriteEnt, key, out var index, false))
        {
            index = insertAt ?? ent.Comp2.AllLayers.Count();
            _sprite.AddBlankLayer(spriteEnt, index);
            _sprite.LayerMapSet(spriteEnt, key, index);
        }

        if (ent.Comp2[index] is not SpriteComponent.Layer layer)
            return;

        var matches = Matches(layer, source);
        if (!matches)
        {
            _sprite.LayerSetData(spriteEnt, index, new PrototypeLayerData
            {
                RsiPath = rsi.Path.ToString(),
                State = source.State.Name,
                Scale = source.Scale,
                Rotation = source.Rotation,
                Offset = source.Offset,
                Visible = true,
                Shader = kind.Shader,
                Color = source.Color,
                RenderingStrategy = source.RenderingStrategy,
            });
            _sprite.LayerSetDirOffset(spriteEnt, index, source.DirOffset);
        }

        if ((!matches || layer.AnimationFrame != source.AnimationFrame) && rsi.TryGetState(source.State, out _))
            _sprite.LayerSetAnimationTime(spriteEnt, index, source.AnimationTime);

        ApplyShader((ent.Owner, ent.Comp2), index, key, kind, ent.Comp1, fit);
    }

    private static bool Matches(SpriteComponent.Layer layer, SpriteComponent.Layer source)
    {
        return layer.Visible
            && layer.ActualRsi == source.ActualRsi
            && layer.State == source.State
            && layer.Scale == source.Scale
            && layer.Rotation == source.Rotation
            && layer.Offset == source.Offset
            && layer.DirOffset == source.DirOffset
            && layer.RenderingStrategy == source.RenderingStrategy
            && layer.Color == source.Color;
    }

    private void RemoveLayers(Entity<StainableComponent> ent, LayerKind kind)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var spriteEnt = (ent.Owner, sprite);
        foreach (var key in kind.ItemKeys)
        {
            _sprite.RemoveLayer(spriteEnt, key, false);
        }

        foreach (var key in kind.SkinKeys)
        {
            _sprite.RemoveLayer(spriteEnt, key, false);
        }
    }

    private void ApplyWorn(EntityUid wearer, StainableComponent stain, HashSet<string> keys, StainFit fit)
    {
        if (!TryComp<SpriteComponent>(wearer, out var sprite))
            return;

        foreach (var key in keys)
        {
            var kind = key.EndsWith(Stain.Suffix) ? Stain : key.EndsWith(Uv.Suffix) ? Uv : null;
            if (kind != null && _sprite.LayerMapTryGet((wearer, sprite), key, out var index, false))
                ApplyShader((wearer, sprite), index, key, kind, stain, fit);
        }
    }

    private void ApplyShader(
        Entity<SpriteComponent> owner,
        int index,
        string key,
        LayerKind kind,
        StainableComponent stain,
        StainFit fit)
    {
        if (owner.Comp[index] is not SpriteComponent.Layer layer || GetInstance(owner, kind, key) is not { } instance)
            return;

        var color = KindColor(kind, stain);
        var size = layer.ActualRsi?.Size.X ?? EyeManager.PixelsPerMeter;
        instance.SetParameter(ColorParameter, color.WithAlpha(MathF.Pow(color.A, fit.Curve)));
        instance.SetParameter(SizeParameter, (float) size);
        instance.SetParameter(GrainParameter, fit.Grain * size / EyeManager.PixelsPerMeter);
        instance.SetParameter(TurnParameter, GetTurn(layer, GetFacing(owner)));
        instance.SetParameter(DisplacedParameter, layer.ShaderPrototype == DisplacedDraw ? 1f : 0f);
        owner.Comp.LayerSetShader(index, instance, kind.Shader);
    }

    private ShaderInstance? GetInstance(EntityUid owner, LayerKind kind, string layerKey)
    {
        var stained = _stained.GetOrNew(owner);
        if (stained.Instances.TryGetValue(layerKey, out var instance))
            return instance;

        if (!_proto.Resolve(kind.Shader, out var proto))
            return null;

        instance = proto.InstanceUnique();
        var hash = unchecked((uint) GetNetEntity(owner).Id * 2654435761u);
        instance.SetParameter(SeedParameter, new Vector2(hash % 251, (hash >> 9) % 251));
        stained.Instances[layerKey] = instance;
        return instance;
    }
}
