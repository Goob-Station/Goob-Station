using Content.Goobstation.Client.Graphics;
using Content.Goobstation.Client.IoC;
using Content.Goobstation.Client.Polls;
using Content.Goobstation.Client.VoiceChat;
using Content.Goobstation.Client.JoinQueue;
using Content.Goobstation.Client.News;
using Content.Goobstation.Common.ServerCurrency;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Entry;

public sealed partial class EntryPoint : GameClient
{
    [Dependency] private GraphicsPresetManager _graphicsPreset = default!;
    [Dependency] private VoiceChatManager _voiceManager = default!;
    [Dependency] private JoinQueueManager _joinQueue = default!;
    [Dependency] private NewsManager _news = default!;
    [Dependency] private PollManager _pollManager = default!;
    [Dependency] private ICommonCurrencyManager _currMan = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    public override void Init()
    {
        ContentGoobClientIoC.Register();

        IoCManager.BuildGraph();
        IoCManager.InjectDependencies(this);

        _prototypeManager.RegisterIgnore("achievement");
    }

    public override void PostInit()
    {
        base.PostInit();

        _graphicsPreset.Initialize();
        _voiceManager.Initialize();
        _joinQueue.Initialize();
        _pollManager.Initialize();
        _currMan.Initialize();
        _news.Initialize();
    }

    public override void Update(ModUpdateLevel level, FrameEventArgs frameEventArgs)
    {
        base.Update(level, frameEventArgs);

        if (level == ModUpdateLevel.FramePostEngine)
            _graphicsPreset.FrameUpdate(frameEventArgs.DeltaSeconds);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        _currMan.Shutdown();
        _voiceManager.Shutdown();
    }
}
