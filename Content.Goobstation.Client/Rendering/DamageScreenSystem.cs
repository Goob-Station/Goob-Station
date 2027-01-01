using Content.Goobstation.Common.CCVar;
using Content.Shared.CCVar;
using Content.Shared.Damage.Components;
using Robust.Client.Player;
using Robust.Shared.Configuration;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class DamageScreenSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;

    private const string RadiationType = "Radiation";

    private const float SplitFade = 0.35f;
    private const float GrainFade = 1.5f;
    private const float FullSplitDamage = 30f;
    private const float FullGrainDamage = 4f;
    private const float MinSplitDamage = 2f;

    public float ColorSplit { get; private set; }
    public float RadiationGrain { get; private set; }

    private EntityUid? _lastPlayer;
    private float _lastOther;
    private float _lastRadiation;
    private bool _splitEnabled;
    private bool _grainEnabled;
    private bool _reducedMotion;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, GoobCVars.HitColorSplit, value => _splitEnabled = value, true);
        Subs.CVar(_cfg, GoobCVars.RadiationGrain, value => _grainEnabled = value, true);
        Subs.CVar(_cfg, CCVars.ReducedMotion, value => _reducedMotion = value, true);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        ColorSplit = Fade(ColorSplit, frameTime, SplitFade);
        RadiationGrain = Fade(RadiationGrain, frameTime, GrainFade);

        var player = _player.LocalEntity;
        if (!TryComp(player, out DamageableComponent? damageable))
        {
            _lastPlayer = null;
            return;
        }

        var radiation = damageable.Damage.DamageDict.TryGetValue(RadiationType, out var value) ? value.Float() : 0f;
        var other = damageable.TotalDamage.Float() - radiation;

        if (_lastPlayer == player)
            OnDamaged(other - _lastOther, radiation - _lastRadiation);

        _lastPlayer = player;
        _lastOther = other;
        _lastRadiation = radiation;
    }

    private void OnDamaged(float other, float radiation)
    {
        if (_splitEnabled && !_reducedMotion && other >= MinSplitDamage)
            ColorSplit = MathF.Max(ColorSplit, Math.Clamp(other / FullSplitDamage, 0.15f, 1f));

        if (_grainEnabled && radiation > 0f)
            RadiationGrain = MathF.Max(RadiationGrain, Math.Clamp(radiation / FullGrainDamage, 0.25f, 1f));
    }

    private static float Fade(float value, float frameTime, float fadeTime)
    {
        value *= MathF.Exp(-frameTime / fadeTime);
        return value < 0.005f ? 0f : value;
    }
}
