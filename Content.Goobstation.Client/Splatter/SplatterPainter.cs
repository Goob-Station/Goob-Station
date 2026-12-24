using System.Numerics;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Splatter;

public sealed class SplatterPainter : IDisposable
{
    public const float PixelSize = 1f / SplatterSheet.ReferenceDensity;

    private const float HalfStamp = 0.5f;
    private const float SmearGloss = 0.8f;
    private const float WetPhase = 0.55f;
    private const float MinShade = 0.86f;
    private const float LumpStrength = 0.9f;
    private const float LumpMinSize = 0.45f;
    private const float LumpMaxSize = 0.8f;
    private const float LandingOvershoot = 1.3f;
    private const float WallSquash = 0.74f;
    private const float RunMinLength = 0.12f;
    private const float RunMaxLength = 0.58f;
    private const float RunMaxDelay = 0.5f;
    private const float RunSettle = 0.9f;
    private const float RunMinWidth = 0.8f;
    private const float RunMaxWidth = 1.15f;
    private const float RunOverlap = 0.05f;
    private const int RunSalt = 64;
    private const int LightSteps = 8;

    public static readonly TimeSpan RunDuration = TimeSpan.FromSeconds(4.5);

    private static readonly Vector2 ScreenLight = new(-0.6f, 0.8f);

    private readonly IPrototypeManager _proto;
    private readonly SplatterStampLibrary _library;

    public readonly SplatterCanvas Canvas;

    public SplatterPainter(IClyde clyde, IPrototypeManager proto, SpriteSystem sprite)
    {
        _proto = proto;
        _library = new SplatterStampLibrary(sprite);
        Canvas = new SplatterCanvas(clyde, proto);
    }

    public static int LightStep(Angle rotation)
    {
        var step = (int) MathF.Round((float) rotation.Theta / MathF.Tau * LightSteps);
        return (step % LightSteps + LightSteps) % LightSteps;
    }

    public static Vector2 LightDirection(int step)
    {
        return new Angle(-MathF.Tau * step / LightSteps).RotateVec(ScreenLight);
    }

    public static float DryProgress(SplatterColor color, TimeSpan time, TimeSpan now)
    {
        return color.DryTime > TimeSpan.Zero
            ? Math.Clamp((float) ((now - time) / color.DryTime), 0f, 1f)
            : 0f;
    }

    public void Drop(Vector2 origin, SplatterDrop drop, SplatterColor color, TimeSpan now, float landing, Vector2i face)
    {
        if (!_proto.Resolve(color.Style, out var style))
            return;

        var smear = drop.Shape == SplatterShape.Smear;
        var size = drop.Size / SplatterShapes.FullSize;
        var half = smear
            ? new Vector2(HalfStamp * size, HalfStamp)
            : new Vector2(HalfStamp * size, HalfStamp * size);
        var strength = drop.Alpha / 255f;

        if (landing < 1f)
        {
            var spread = Overshoot(Math.Clamp(landing, 0f, 1f));
            if (smear)
                strength *= Math.Clamp(landing, 0f, 1f);
            else if (drop.Shape == SplatterShape.Streak)
                half *= new Vector2(0.3f + 0.7f * spread, 0.6f + 0.4f * spread);
            else
                half *= 0.4f + 0.6f * spread;
        }

        var dry = DryProgress(color, drop.Time, now);
        var shade = MinShade + (1f - MinShade) * (drop.Shade - SplatterShapes.MinShade) / (255f - SplatterShapes.MinShade);
        var moisture = Moisture(style, dry, smear ? SmearGloss : 1f);
        var position = origin + new Vector2(drop.X, drop.Y) * PixelSize;
        var stamp = _library.Get(drop.Shape, drop.Variant, Hash(drop, 0));
        var squash = new Vector2(face.X != 0 ? WallSquash : 1f, face.Y != 0 ? WallSquash : 1f);
        var tint = Color.InterpolateBetween(color.Fresh, color.Dried, Smooth(dry));
        var surface = new SplatterSurface(moisture, smear ? 1f : 0f, color.Fresh.A);

        if (face != Vector2i.Zero)
            Runs(origin, position, face, drop, now - drop.Time, size, tint, surface, strength);

        Canvas.Stamp(stamp,
            position,
            half,
            SplatterShapes.UnpackDirection(drop.Direction),
            Shade(tint, shade),
            surface,
            strength,
            squash);

        if (!smear && style.Speckles.Count > 0)
            Lumps(position, drop, style, dry, shade, moisture, size, strength, squash);
    }

    public void Dispose()
    {
        Canvas.Dispose();
    }

    private void Runs(
        Vector2 origin,
        Vector2 position,
        Vector2i face,
        SplatterDrop drop,
        TimeSpan age,
        float size,
        Color color,
        SplatterSurface surface,
        float strength)
    {
        Vector2 down = face;
        var along = new Vector2(-down.Y, down.X);
        var room = 0.5f - Vector2.Dot(position - origin, down);
        if (room <= 0f)
            return;

        var angle = MathF.Atan2(down.Y, down.X);
        var count = RunCount(drop.Shape);
        for (var i = 0; i < count; i++)
        {
            var salt = RunSalt + i * 6;
            if (Hash(drop, salt) >= RunChance(drop.Shape))
                continue;

            var seconds = (float) age.TotalSeconds - Hash(drop, salt + 1) * RunMaxDelay;
            if (seconds <= 0f)
                continue;

            var target = (RunMinLength + (RunMaxLength - RunMinLength) * Hash(drop, salt + 2)) * size;
            var length = MathF.Min(1f, MathF.Min(room, target) * (1f - MathF.Exp(-seconds / RunSettle)) + RunOverlap);
            var side = (Hash(drop, salt + 3) - 0.5f) * 2f * RunSpread(drop.Shape) * size * PixelSize;
            var width = RunMinWidth + (RunMaxWidth - RunMinWidth) * Hash(drop, salt + 4);
            var stamp = _library.GetRun((int) (Hash(drop, salt + 5) * 256f));
            var uv = stamp.UV;

            Canvas.Stamp(stamp with { UV = new Box2(uv.Right - uv.Width * length, uv.Bottom, uv.Right, uv.Top) },
                position + along * side + down * (length / 2f - RunOverlap),
                new Vector2(length / 2f, HalfStamp * width),
                angle,
                color,
                surface,
                strength,
                Vector2.One);
        }
    }

    private void Lumps(
        Vector2 position,
        SplatterDrop drop,
        SplatterStylePrototype style,
        float dry,
        float shade,
        float moisture,
        float size,
        float strength,
        Vector2 squash)
    {
        var radius = LumpRadius(drop.Shape) * size * PixelSize;
        var count = LumpCount(drop.Shape);
        for (var i = 0; i < count; i++)
        {
            var salt = i * 6 + 1;
            if (Hash(drop, salt) >= style.SpeckleChance
                || PickSpeckle(style, Hash(drop, salt + 1)) is not { } speckle)
                continue;

            var angle = Hash(drop, salt + 2) * MathF.Tau;
            var distance = MathF.Sqrt(Hash(drop, salt + 3)) * radius;
            var offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * squash * distance;
            var half = HalfStamp * (LumpMinSize + (LumpMaxSize - LumpMinSize) * Hash(drop, salt + 4));
            var tint = style.DryTint;
            var dried = new Color(speckle.R * tint.R, speckle.G * tint.G, speckle.B * tint.B, speckle.A);

            Canvas.Stamp(_library.Get(SplatterShape.Chunk, (int) (Hash(drop, salt + 5) * 256f), 0f),
                position + offset,
                new Vector2(half, half),
                angle,
                Shade(Color.InterpolateBetween(speckle, dried, Smooth(dry)), shade),
                new SplatterSurface(moisture, 0f, 1f),
                strength * speckle.A * LumpStrength,
                squash);
        }
    }

    private static Color? PickSpeckle(SplatterStylePrototype style, float roll)
    {
        var total = 0f;
        foreach (var speckle in style.Speckles)
        {
            total += speckle.Weight;
        }

        if (total <= 0f)
            return null;

        roll *= total;
        foreach (var speckle in style.Speckles)
        {
            roll -= speckle.Weight;
            if (roll <= 0f)
                return speckle.Color;
        }

        return style.Speckles[^1].Color;
    }

    private static int RunCount(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Splat => 3,
            SplatterShape.Drip or SplatterShape.Smear => 0,
            _ => 1,
        };
    }

    private static float RunChance(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Splat => 0.75f,
            SplatterShape.Drop => 0.55f,
            _ => 0.35f,
        };
    }

    private static float RunSpread(SplatterShape shape)
    {
        return shape == SplatterShape.Splat ? 5.5f : 0.8f;
    }

    private static int LumpCount(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Splat => 4,
            SplatterShape.Chunk => 3,
            SplatterShape.Drop => 2,
            _ => 1,
        };
    }

    private static float LumpRadius(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Drip => 1.2f,
            SplatterShape.Splat => 5.2f,
            SplatterShape.Streak => 2.2f,
            _ => 2.6f,
        };
    }

    private static float Moisture(SplatterStylePrototype style, float dry, float gloss)
    {
        return Math.Clamp(style.Gloss * gloss * (1f - dry / WetPhase), 0f, 1f);
    }

    private static float Smooth(float value)
    {
        return value * value * (3f - 2f * value);
    }

    private static float Overshoot(float progress)
    {
        var back = progress - 1f;
        return 1f + (LandingOvershoot + 1f) * back * back * back + LandingOvershoot * back * back;
    }

    private static Color Shade(Color color, float shade)
    {
        return new Color(color.R * shade, color.G * shade, color.B * shade, color.A);
    }

    private static float Hash(SplatterDrop drop, int salt)
    {
        unchecked
        {
            var h = (uint) (drop.X * 73856093) ^ (uint) (drop.Y * 19349663) ^ (uint) (salt * 83492791);
            h ^= drop.Variant * 2654435761u;
            h ^= (uint) (drop.Shade << 8 | drop.Size) * 0x9E3779B1u;
            h ^= (uint) ((int) drop.Shape * 257 + drop.Direction) * 0x85EBCA77u;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
