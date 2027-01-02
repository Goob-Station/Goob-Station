using System.Numerics;
using Content.Goobstation.UIKit.UserInterface.Lobby;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Utility;

namespace Content.Goobstation.UIKit.UserInterface.Humanoid;

public enum MarkingTileTint : byte
{
    None,
    Skin,
    Eyes,
    Marking,
}

public sealed class MarkingTileColors
{
    public Color Skin = Color.White;
    public Color Eyes = Color.White;
    public List<Color> Marking = new();

    public Color Get(MarkingTileTint tint, int layer)
    {
        return tint switch
        {
            MarkingTileTint.Skin => Skin,
            MarkingTileTint.Eyes => Eyes,
            MarkingTileTint.None => Color.White,
            _ => Marking.Count == 0 ? Color.White : Marking[Math.Min(layer, Marking.Count - 1)],
        };
    }
}

public readonly record struct MarkingTileLayer(Texture Texture, MarkingTileTint Tint, int ColorLayer, HumanoidVisualLayers? Slot = null, IRsiStateLike? Animation = null);

public sealed class MarkingTile : ContainerButton
{
    public const float TileWidth = 84;
    public const float WideTileWidth = 112;
    private const float ArtSize = 64;

    private static readonly Color NameColor = Color.FromHex("#9aa1a8");

    private readonly LayeredTextureControl _art;
    private readonly Label _star;
    private readonly Label _animatedBadge;

    public string? MarkingId { get; }
    public string DisplayName { get; }

    public event Action<MarkingTile>? RightClicked;

    public MarkingTile(string? markingId, string displayName, MarkingTileColors colors, List<MarkingTileLayer> layers, UIBox2 region, EntityUid? doll, float width = TileWidth, MarkingCategories? hiddenCategory = null, Direction direction = Direction.South)
    {
        MarkingId = markingId;
        DisplayName = displayName;
        ToggleMode = true;
        SetWidth = width;
        StyleClasses.Add(HullStyleClasses.Slot);
        ToolTip = displayName;

        _art = new LayeredTextureControl(colors, layers, region, doll, hiddenCategory, direction)
        {
            SetSize = new Vector2(ArtSize, ArtSize),
            HorizontalAlignment = HAlignment.Center,
        };
        _star = new Label
        {
            Text = "★",
            StyleClasses = { HullStyleClasses.PostNew },
            HorizontalAlignment = HAlignment.Right,
            VerticalAlignment = VAlignment.Top,
            Visible = false,
        };

        _animatedBadge = new Label
        {
            Text = Loc.GetString("marking-tiles-animated-badge"),
            StyleClasses = { HullStyleClasses.PostNew },
            HorizontalAlignment = HAlignment.Left,
            VerticalAlignment = VAlignment.Top,
            Visible = false,
        };

        var column = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 2,
        };
        column.AddChild(_art);
        var name = new RichTextLabel
        {
            HorizontalExpand = true,
            Margin = new Thickness(2, 0),
            MouseFilter = MouseFilterMode.Ignore,
            StyleClasses = { HullStyleClasses.TileName },
        };
        name.SetMessage(FormattedMessage.FromUnformatted(displayName), defaultColor: NameColor);
        column.AddChild(name);

        AddChild(column);
        AddChild(_star);
        AddChild(_animatedBadge);

        OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIRightClick)
                return;

            RightClicked?.Invoke(this);
            args.Handle();
        };
    }

    public bool Animated
    {
        get => _animatedBadge.Visible;
        set
        {
            _animatedBadge.Visible = value;
            ToolTip = value ? Loc.GetString("marking-tiles-animated-tooltip", ("name", DisplayName)) : DisplayName;
        }
    }

    public bool Favourite
    {
        get => _star.Visible;
        set => _star.Visible = value;
    }
}
