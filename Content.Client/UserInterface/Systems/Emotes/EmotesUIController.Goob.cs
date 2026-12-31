using System.Linq;
using System.Numerics;
using Content.Client.Gameplay;
using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Goobstation.Common.Emoting;
using Content.Goobstation.Shared.Emoting.Interactions;
using Content.Shared.IdentityManagement;
using Robust.Client.Input;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Emotes;

public sealed partial class EmotesUIController
{
    [Dependency] private readonly IInputManager _inputManager = default!;
    [Dependency] private readonly IStateManager _stateManager = default!;

    private const int MaxInteractionCandidates = 6;
    private const float InteractionRefreshInterval = 0.2f;

    private static ResPath EmoteMenuRsi => new("/Textures/_Goobstation/Interface/Emotes/emote_menu.rsi");

    private static SpriteSpecifier GeneralCategoryIcon =>
        new SpriteSpecifier.Rsi(EmoteMenuRsi, "general");

    private static SpriteSpecifier HandsCategoryIcon =>
        new SpriteSpecifier.Rsi(EmoteMenuRsi, "hands");

    private static SpriteSpecifier VocalCategoryIcon =>
        new SpriteSpecifier.Rsi(EmoteMenuRsi, "vocal");

    private static SpriteSpecifier FaceCategoryIcon =>
        new SpriteSpecifier.Rsi(EmoteMenuRsi, "face");

    private static SpriteSpecifier BodyCategoryIcon =>
        new SpriteSpecifier.Rsi(EmoteMenuRsi, "body");

    private static SpriteSpecifier DefaultInteractionIcon =>
        new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/dot.svg.192dpi.png"));

    private EntityUid? _interactionTarget;
    private RadialMenuButton? _interactionLink;
    private RadialContainer? _interactionLayer;
    private float _interactionRefreshAccumulator;
    private readonly Dictionary<string, EmoteInteraction> _interactions = new();
    private readonly Dictionary<string, (RadialMenuButton Button, string Signature)> _interactionButtons = new();
    private readonly Dictionary<string, (RadialMenuButton Link, RadialContainer Layer)> _interactionGroups = new();

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_menu == null || _interactionTarget == null)
            return;

        _interactionRefreshAccumulator += args.DeltaSeconds;
        if (_interactionRefreshAccumulator < InteractionRefreshInterval)
            return;

        _interactionRefreshAccumulator = 0f;
        RefreshInteractions();
    }

    private void SetupInteractions(bool centered)
    {
        ClearInteractions();

        if (centered
            || _menu?.RootLayer is not { } root
            || _playerManager.LocalEntity is not { } player
            || FindInteractionTarget(player) is not { } target)
            return;

        _interactionTarget = target;
        _interactionLayer = _menu.AddLayer();
        _interactionLink = _menu.CreateButton(new RadialMenuNestedLayerOption(Array.Empty<RadialMenuOptionBase>())
        {
            IconSpecifier = RadialMenuIconSpecifier.With(target),
            ToolTip = Loc.GetString("emote-menu-category-interactions",
                ("target", Identity.Name(target, EntityManager, player))),
        });
        _interactionLink.TargetLayer = _interactionLayer;
        root.AddChild(_interactionLink);
        _interactionLink.SetPositionInParent(0);

        RefreshInteractions(false);
    }

    private void ClearInteractions()
    {
        _interactionTarget = null;
        _interactionLink = null;
        _interactionLayer = null;
        _interactionRefreshAccumulator = 0f;
        _interactions.Clear();
        _interactionButtons.Clear();
        _interactionGroups.Clear();
    }

    private EntityUid? FindInteractionTarget(EntityUid player)
    {
        if (FindViewport(UIManager.CurrentlyHovered) is not { } viewport
            || !_inputManager.MouseScreenPosition.IsValid
            || _stateManager.CurrentState is not GameplayStateBase gameplay)
            return null;

        var coords = viewport.PixelToMap(_inputManager.MouseScreenPosition.Position);
        var system = EntityManager.System<EmoteInteractionsSystem>();
        EntityUid? fallback = null;
        foreach (var candidate in gameplay.GetClickableEntities(coords).Take(MaxInteractionCandidates))
        {
            fallback ??= candidate;
            if (system.GetInteractions(player, candidate).Count > 0)
                return candidate;
        }

        return fallback;
    }

    private static IViewportControl? FindViewport(Control? control)
    {
        for (; control != null; control = control.Parent)
        {
            if (control is IViewportControl viewport)
                return viewport;
        }

        return null;
    }

    private void RefreshInteractions(bool forceLayout = true)
    {
        if (_menu == null
            || _interactionLayer == null
            || _interactionLink == null
            || _interactionTarget is not { } target
            || _playerManager.LocalEntity is not { } player)
            return;

        var interactions = EntityManager.EntityExists(target)
            ? EntityManager.System<EmoteInteractionsSystem>().GetInteractions(player, target)
            : new List<EmoteInteraction>();

        _interactions.Clear();
        foreach (var interaction in interactions)
        {
            _interactions[interaction.Id] = interaction;
        }

        foreach (var (id, (button, signature)) in _interactionButtons.ToArray())
        {
            if (_interactions.TryGetValue(id, out var current) && Signature(current) == signature)
                continue;

            button.Orphan();
            _interactionButtons.Remove(id);
        }

        var orders = new Dictionary<Control, List<Control>>();
        var seenGroups = new HashSet<string>();
        foreach (var interaction in interactions)
        {
            if (!_interactionButtons.TryGetValue(interaction.Id, out var entry))
            {
                entry = (CreateInteractionButton(interaction), Signature(interaction));
                _interactionButtons[interaction.Id] = entry;
            }
            else
            {
                entry.Button.ToolTip = InteractionTooltip(interaction);
            }

            Control layer = _interactionLayer;
            string? key = null;
            if (interaction.ParentGroup is { } parent)
                layer = EnterGroup(ref key, parent, interaction.ParentGroupIcon, layer, orders, seenGroups);
            if (interaction.Group is { } group)
                layer = EnterGroup(ref key, group, interaction.GroupIcon, layer, orders, seenGroups);

            Place(entry.Button, layer);
            AddOrdered(orders, layer, entry.Button);
        }

        foreach (var (key, (link, layer)) in _interactionGroups.ToArray())
        {
            if (seenGroups.Contains(key))
                continue;

            link.Orphan();
            if (!_menu.IsActiveLayer(layer))
            {
                layer.Orphan();
                _interactionGroups.Remove(key);
            }
        }

        foreach (var (layer, order) in orders)
        {
            Reorder(layer, order);
        }

        _interactionLink.Visible = interactions.Count > 0;

        if (!forceLayout)
            return;

        if (_menu.RootLayer is { } root)
            ForceLayout(root);
        ForceLayout(_interactionLayer);
        foreach (var (_, layer) in _interactionGroups.Values)
        {
            ForceLayout(layer);
        }
    }

    private static void ForceLayout(Control layer)
    {
        if (!layer.Visible || layer.Size == Vector2.Zero)
            return;

        layer.Measure(layer.Size);
        layer.Arrange(UIBox2.FromDimensions(layer.Position, layer.Size));
    }

    private Control EnterGroup(
        ref string? key,
        string name,
        SpriteSpecifier? icon,
        Control parentLayer,
        Dictionary<Control, List<Control>> orders,
        HashSet<string> seenGroups)
    {
        key = key == null ? name : $"{key}\n{name}";
        var (link, layer) = GetOrCreateGroup(key, name, icon, parentLayer);
        seenGroups.Add(key);
        AddOrdered(orders, parentLayer, link);
        return layer;
    }

    private (RadialMenuButton Link, RadialContainer Layer) GetOrCreateGroup(
        string key,
        string name,
        SpriteSpecifier? icon,
        Control parentLayer)
    {
        if (_interactionGroups.TryGetValue(key, out var existing))
        {
            Place(existing.Link, parentLayer);
            return existing;
        }

        var layer = _menu!.AddLayer();
        var link = _menu.CreateButton(new RadialMenuNestedLayerOption(Array.Empty<RadialMenuOptionBase>())
        {
            IconSpecifier = RadialMenuIconSpecifier.With(icon ?? DefaultInteractionIcon),
            ToolTip = name,
        });
        link.TargetLayer = layer;
        parentLayer.AddChild(link);

        var created = (link, layer);
        _interactionGroups[key] = created;
        return created;
    }

    private static void AddOrdered(Dictionary<Control, List<Control>> orders, Control layer, Control control)
    {
        if (!orders.TryGetValue(layer, out var order))
        {
            order = new List<Control>();
            orders[layer] = order;
        }

        if (!order.Contains(control))
            order.Add(control);
    }

    private RadialMenuButton CreateInteractionButton(EmoteInteraction interaction)
    {
        return _menu!.CreateButton(new RadialMenuActionOption<string>(HandleInteractionClick, interaction.Id)
        {
            IconSpecifier = interaction.IconEntity is { } iconEntity && EntityManager.EntityExists(iconEntity)
                ? RadialMenuIconSpecifier.With(iconEntity)
                : RadialMenuIconSpecifier.With(interaction.Icon ?? DefaultInteractionIcon),
            ToolTip = InteractionTooltip(interaction),
        });
    }

    private static string InteractionTooltip(EmoteInteraction interaction)
    {
        return interaction.Description is { } description
            ? $"{interaction.Name}\n{description}"
            : interaction.Name;
    }

    private static string Signature(EmoteInteraction interaction)
    {
        return $"{interaction.ParentGroup}|{interaction.Group}|{interaction.Icon}|{interaction.IconEntity}";
    }

    private static void Place(Control control, Control parent)
    {
        if (control.Parent == parent)
            return;

        control.Orphan();
        parent.AddChild(control);
    }

    private static void Reorder(Control parent, List<Control> order)
    {
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i].Parent == parent)
                order[i].SetPositionInParent(i);
        }
    }

    private void HandleInteractionClick(string id)
    {
        if (_interactionTarget is not { } target || !_interactions.TryGetValue(id, out var interaction))
            return;

        if (interaction.Disabled)
        {
            EntityManager.System<PopupSystem>().PopupCursor(interaction.Description ?? interaction.Name);
            return;
        }

        EntityManager.System<EmoteInteractionsSystem>().RequestInteraction(target, id);
    }
}
