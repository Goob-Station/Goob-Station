using Content.Client.Graphics;
using Content.Goobstation.Client.PAI;
using Content.Goobstation.Shared.MentorHelp;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.MentorHelp;

public sealed partial class MentorHologramVisualsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private PaiHologramSystem _pai = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ProtoId<ShaderPrototype> HologramShader = "PaiHologram";

    private const string PostShaderId = "mentor-hologram";
    private const float RevealTime = 0.4f;

    private readonly Dictionary<EntityUid, ShaderInstance> _shaders = new();

    public override void Shutdown()
    {
        base.Shutdown();

        foreach (var shader in _shaders.Values)
        {
            shader.Dispose();
        }

        _shaders.Clear();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        foreach (var (uid, shader) in _shaders)
        {
            if (!TryComp<MentorHologramComponent>(uid, out var hologram))
                continue;

            var elapsed = (float) (_timing.CurTime - hologram.ProjectedAt).TotalSeconds;
            shader.SetParameter("tint", hologram.Color);
            shader.SetParameter("reveal", Math.Clamp(elapsed / RevealTime, 0f, 1f));
        }
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<MentorHologramComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var shader = _prototype.Index(HologramShader).InstanceUnique();
        shader.SetParameter("tint", ent.Comp.Color);
        shader.SetParameter("reveal", 0f);
        shader.SetParameter("glitch", 0f);
        _shaders[ent] = shader;

        _sprite.SetPostShader((ent, sprite), new SpriteComponent.PostShaderArgs(PostShaderId, shader)
        {
            Before = ContentPostShaderIds.BeforeOutlines,
        });

        UpdateChassis(ent);
    }

    [SubscribeLocalEvent]
    private void OnState(Entity<MentorHologramComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateChassis(ent);
    }

    private void UpdateChassis(Entity<MentorHologramComponent> ent)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite) && _prototype.TryIndex(ent.Comp.Chassis, out var chassis))
            _pai.SetChassisLayers((ent, sprite), chassis, Color.White);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MentorHologramComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.RemovePostShader((ent, sprite), PostShaderId);

        if (_shaders.Remove(ent, out var shader))
            shader.Dispose();
    }
}
