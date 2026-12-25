using Content.Goobstation.Shared.Splatter;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Utility;

namespace Content.Goobstation.Client.Splatter;

public readonly record struct SplatterStamp(Texture Atlas, Box2 UV);

public sealed class SplatterStampLibrary
{
    private const int SmearAlternates = 4;
    private const int RunVariants = 3;
    private const float NearInset = 0.5f;
    private const float FarInset = 0.004f;

    private static readonly ResPath Sprite = new("/Textures/_Goobstation/Effects/splatter.rsi");

    private readonly SplatterStamp[] _drips;
    private readonly SplatterStamp[] _drops;
    private readonly SplatterStamp[] _splats;
    private readonly SplatterStamp[] _streaks;
    private readonly SplatterStamp[] _smears;
    private readonly SplatterStamp[] _chunks;
    private readonly SplatterStamp[] _runs;

    public SplatterStampLibrary(SpriteSystem sprite)
    {
        _drips = Load(sprite, "drip", SplatterShapes.Variants(SplatterShape.Drip));
        _drops = Load(sprite, "drop", SplatterShapes.Variants(SplatterShape.Drop));
        _splats = Load(sprite, "splat", SplatterShapes.Variants(SplatterShape.Splat));
        _streaks = Load(sprite, "streak", SplatterShapes.Variants(SplatterShape.Streak));
        _smears = Load(sprite, "smear", SplatterShapes.SmearStrengths * SmearAlternates);
        _chunks = Load(sprite, "chunk", SplatterShapes.Variants(SplatterShape.Chunk));
        _runs = Load(sprite, "run", RunVariants);
    }

    public SplatterStamp Get(SplatterShape shape, int variant, float alternate)
    {
        if (shape == SplatterShape.Smear)
            variant = variant * SmearAlternates + (int) (alternate * SmearAlternates);

        var stamps = shape switch
        {
            SplatterShape.Drip => _drips,
            SplatterShape.Drop => _drops,
            SplatterShape.Splat => _splats,
            SplatterShape.Streak => _streaks,
            SplatterShape.Smear => _smears,
            _ => _chunks,
        };

        return stamps[variant % stamps.Length];
    }

    public SplatterStamp GetRun(int variant)
    {
        return _runs[variant % _runs.Length];
    }

    private static SplatterStamp[] Load(SpriteSystem sprite, string name, int count)
    {
        var stamps = new SplatterStamp[count];
        for (var i = 0; i < count; i++)
        {
            stamps[i] = Resolve(sprite.Frame0(new SpriteSpecifier.Rsi(Sprite, $"{name}{i + 1}")));
        }

        return stamps;
    }

    private static SplatterStamp Resolve(Texture texture)
    {
        if (texture is not AtlasTexture atlas)
            return new SplatterStamp(texture, new Box2(0f, 0f, 1f, 1f));

        var source = atlas.SourceTexture;
        var width = (float) source.Width;
        var height = (float) source.Height;
        var region = atlas.SubRegion;
        return new SplatterStamp(source, new Box2(
            (region.Left + NearInset) / width,
            (height - region.Bottom + NearInset) / height,
            (region.Right - FarInset) / width,
            (height - region.Top - FarInset) / height));
    }
}
