// SPDX-License-Identifier: MIT

using Content.Server.Chat.Systems;
using Content.Server.Emoting.Components;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Hands.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Emoting.Systems;

public sealed partial class BodyEmotesSystem : EntitySystem // Goob
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly ChatSystem _chat = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BodyEmotesComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BodyEmotesComponent, EmoteEvent>(OnEmote);
    }

    private void OnStartup(EntityUid uid, BodyEmotesComponent component, ComponentStartup args)
    {
        if (component.SoundsId == null)
            return;
        _proto.TryIndex(component.SoundsId, out component.Sounds);
    }

    private void OnEmote(EntityUid uid, BodyEmotesComponent component, ref EmoteEvent args)
    {
        if (args.Handled)
            return;

        var cat = args.Emote.Category;
        if (cat.HasFlag(EmoteCategory.Hands))
        {
            args.Handled = TryEmoteHands(uid, args.Emote, component);
        }
        else if (cat is EmoteCategory.General or EmoteCategory.Face or EmoteCategory.Body) // Goob
        {
            args.Handled = TryPlayBodySound(uid, component, args.Emote); // Goob
        }
    }

    private bool TryEmoteHands(EntityUid uid, EmotePrototype emote, BodyEmotesComponent component)
    {
        // check that user actually has hands to do emote sound
        if (!TryComp(uid, out HandsComponent? hands) || hands.Count <= 0)
            return false;

        return TryPlayBodySound(uid, component, emote); // Goob
    }
}