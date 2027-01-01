using Content.Goobstation.Common.Graphics;
using Robust.Shared.Configuration;

namespace Content.Goobstation.Client.Graphics;

public abstract class GraphicsPresetEntry
{
    public abstract void Apply(IConfigurationManager cfg, GraphicsPresetLevel level);

    public abstract bool Matches(IConfigurationManager cfg, GraphicsPresetLevel level);

    public abstract bool IsDefault(IConfigurationManager cfg);

    public abstract void Subscribe(IConfigurationManager cfg, Action onChanged);
}

public sealed class GraphicsPresetEntry<T>(CVarDef<T> cVar, T low, T medium, T high, T ultra) : GraphicsPresetEntry
    where T : notnull
{
    public override void Apply(IConfigurationManager cfg, GraphicsPresetLevel level)
    {
        cfg.SetCVar(cVar, Get(level));
    }

    public override bool Matches(IConfigurationManager cfg, GraphicsPresetLevel level)
    {
        return AreEqual(cfg.GetCVar(cVar), Get(level));
    }

    public override bool IsDefault(IConfigurationManager cfg)
    {
        return AreEqual(cfg.GetCVar(cVar), cVar.DefaultValue);
    }

    public override void Subscribe(IConfigurationManager cfg, Action onChanged)
    {
        cfg.OnValueChanged(cVar, _ => onChanged());
    }

    private T Get(GraphicsPresetLevel level)
    {
        return level switch
        {
            GraphicsPresetLevel.Low => low,
            GraphicsPresetLevel.Medium => medium,
            GraphicsPresetLevel.Ultra => ultra,
            _ => high,
        };
    }

    private static bool AreEqual(T a, T b)
    {
        if (a is float x && b is float y)
            return MathHelper.CloseToPercent(x, y);

        return EqualityComparer<T>.Default.Equals(a, b);
    }
}
