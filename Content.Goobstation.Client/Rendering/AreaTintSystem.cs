using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.Rendering;
using Content.Shared.Random.Rules;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class AreaTintSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private RulesSystem _rules = default!;

    private const float FadeTime = 0.8f;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    public ColorGrade Current { get; private set; } = ColorGrade.Identity;

    private readonly List<AreaTintPrototype> _tints = new();
    private ColorGrade _target = ColorGrade.Identity;
    private TimeSpan _nextCheck;
    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, GoobCVars.AreaTints, value => _enabled = value, true);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        LoadPrototypes();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<AreaTintPrototype>())
            LoadPrototypes();
    }

    private void LoadPrototypes()
    {
        _tints.Clear();
        _tints.AddRange(_proto.EnumeratePrototypes<AreaTintPrototype>());
        _tints.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_timing.RealTime >= _nextCheck)
        {
            _nextCheck = _timing.RealTime + CheckInterval;
            _target = FindTint();
        }

        Current = ColorGrade.Lerp(Current, _target, 1f - MathF.Exp(-frameTime / FadeTime));
    }

    private ColorGrade FindTint()
    {
        if (!_enabled || _player.LocalEntity is not { } player)
            return ColorGrade.Identity;

        foreach (var tint in _tints)
        {
            if (_proto.TryIndex(tint.Rules, out var rules) && _rules.IsTrue(player, rules))
                return ColorGrade.From(tint);
        }

        return ColorGrade.Identity;
    }
}
