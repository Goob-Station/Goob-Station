using System.Linq;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.Audio;
using Robust.Client.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Audio;

public sealed partial class SoundCategorySystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private const float SilentGain = 0.0001f;

    private bool _anyScaled;
    private readonly Dictionary<SoundCategory, float> _gains = new();
    private readonly Dictionary<string, SoundCategory> _files = new();
    private readonly List<(string Prefix, SoundCategory Category)> _prefixes = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(AudioSystem));

        BindVolume(SoundCategory.Effects, GoobCVars.EffectsVolume);
        BindVolume(SoundCategory.Footsteps, GoobCVars.FootstepsVolume);
        BindVolume(SoundCategory.Handling, GoobCVars.HandlingVolume);
        BindVolume(SoundCategory.Combat, GoobCVars.CombatVolume);
        BindVolume(SoundCategory.Voice, GoobCVars.VoiceVolume);
        BindVolume(SoundCategory.Announcement, GoobCVars.AnnouncementVolume);
        LoadPrototypes();
    }

    private void BindVolume(SoundCategory category, CVarDef<float> cvar)
    {
        Subs.CVar(_cfg,
            cvar,
            value =>
            {
                _gains[category] = value;
                _anyScaled = _gains.Values.Any(gain => !MathHelper.CloseTo(gain, 1f));
            },
            true);
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<SoundCategoryPrototype>() || args.WasModified<SoundCollectionPrototype>())
            LoadPrototypes();
    }

    private void LoadPrototypes()
    {
        _files.Clear();
        _prefixes.Clear();

        foreach (var proto in _proto.EnumeratePrototypes<SoundCategoryPrototype>())
        {
            foreach (var prefix in proto.Paths)
            {
                _prefixes.Add((prefix, proto.Category));
            }

            foreach (var collection in proto.Collections)
            {
                foreach (var file in _proto.Index(collection).PickFiles)
                {
                    _files[file.ToString()] = proto.Category;
                }
            }
        }

        _prefixes.Sort((a, b) => b.Prefix.Length.CompareTo(a.Prefix.Length));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!_anyScaled)
            return;

        var query = AllEntityQuery<AudioComponent>();
        while (query.MoveNext(out var audio))
        {
            if (audio.Gain <= 0f
                || !_gains.TryGetValue(GetCategory(audio), out var gain)
                || MathHelper.CloseTo(gain, 1f))
                continue;

            audio.Volume = audio.Params.Volume + SharedAudioSystem.GainToVolume(MathF.Max(gain, SilentGain));
        }
    }

    private SoundCategory GetCategory(AudioComponent audio)
    {
        if (!_files.TryGetValue(audio.FileName, out var category))
        {
            category = FindByPrefix(audio.FileName);
            _files[audio.FileName] = category;
        }

        return category == SoundCategory.Effects && audio.Global ? SoundCategory.Ignore : category;
    }

    private SoundCategory FindByPrefix(string file)
    {
        foreach (var (prefix, category) in _prefixes)
        {
            if (file.StartsWith(prefix))
                return category;
        }

        return file.StartsWith("/Audio/") ? SoundCategory.Effects : SoundCategory.Ignore;
    }
}
