using System.Linq;
using Content.Client.Graphics;
using Content.Client.Viewport;
using Content.Goobstation.Shared.Highlight;
using Content.Shared.CCVar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Highlight;

public sealed partial class EntityHighlightSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ProtoId<ShaderPrototype> HighlightShader = "EntityHighlight";

    private const float OutlineWidth = 2f;
    private const float PulsesPerSecond = 0.9f;
    private const float MinAlpha = 0.25f;
    private const float MaxAlpha = 1f;
    private const float SteadyAlpha = 0.85f;

    private readonly Dictionary<NetEntity, Highlight> _highlights = new();

    public override void Shutdown()
    {
        base.Shutdown();

        foreach (var source in _highlights.Keys.ToArray())
        {
            Clear(source);
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_highlights.Count == 0)
            return;

        var alpha = SteadyAlpha;
        if (!_config.GetCVar(CCVars.ReducedMotion))
        {
            var wave = 0.5f + 0.5f * MathF.Sin((float) _timing.RealTime.TotalSeconds * MathF.Tau * PulsesPerSecond);
            alpha = MathHelper.Lerp(MinAlpha, MaxAlpha, wave);
        }

        var width = OutlineWidth * _eye.MainViewport.GetRenderScale();

        foreach (var (source, highlight) in _highlights.ToArray())
        {
            if (_timing.CurTime >= highlight.ExpiresAt || Deleted(highlight.Target))
            {
                Clear(source);
                continue;
            }

            highlight.Shader.SetParameter("outline_color", highlight.Color.WithAlpha(alpha));
            highlight.Shader.SetParameter("outline_width", width);
        }
    }

    [SubscribeNetworkEvent]
    private void OnHighlight(EntityHighlightEvent ev)
    {
        Clear(ev.Source);

        if (!TryGetEntity(ev.Target, out var target) || !TryComp<SpriteComponent>(target, out var sprite))
            return;

        var shader = _prototype.Index(HighlightShader).InstanceUnique();
        shader.SetParameter("outline_fullbright", true);
        shader.SetParameter("outline_color", ev.Color.WithAlpha(MinAlpha));
        shader.SetParameter("outline_width", OutlineWidth);

        _highlights[ev.Source] = new Highlight(target.Value, shader, ev.Color, ev.ExpiresAt);
        _sprite.SetPostShader((target.Value, sprite), new SpriteComponent.PostShaderArgs(GetShaderId(ev.Source), shader)
        {
            Before = ContentPostShaderIds.BeforeOutlines,
            After = ContentPostShaderIds.AfterBaseEffects,
        });
    }

    private void Clear(NetEntity source)
    {
        if (!_highlights.Remove(source, out var highlight))
            return;

        if (TryComp<SpriteComponent>(highlight.Target, out var sprite))
            _sprite.RemovePostShader((highlight.Target, sprite), GetShaderId(source));

        highlight.Shader.Dispose();
    }

    private static string GetShaderId(NetEntity source)
    {
        return $"entity-highlight-{source.Id}";
    }

    private sealed class Highlight(EntityUid target, ShaderInstance shader, Color color, TimeSpan expiresAt)
    {
        public readonly EntityUid Target = target;
        public readonly ShaderInstance Shader = shader;
        public readonly Color Color = color;
        public readonly TimeSpan ExpiresAt = expiresAt;
    }
}
