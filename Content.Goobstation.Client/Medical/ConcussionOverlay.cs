using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Medical;

public sealed partial class ConcussionOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Concussion";

    private readonly IEntityManager _entMan;
    private readonly IPlayerManager _player;
    private readonly ShaderInstance _shader;

    public float Strength;
    public float Impact;
    public bool ReducedMotion;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    public ConcussionOverlay(IEntityManager entMan, IPlayerManager player, IPrototypeManager proto)
    {
        _entMan = entMan;
        _player = player;
        _shader = proto.Index(Shader).InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _entMan.TryGetComponent(_player.LocalEntity, out EyeComponent? eye) && args.Viewport.Eye == eye.Eye;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("strength", Strength);
        _shader.SetParameter("impact", ReducedMotion ? 0f : Impact);
        _shader.SetParameter("sway", ReducedMotion ? 0f : 1f);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
