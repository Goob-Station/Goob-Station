using Robust.Client.Input;

namespace Content.Client.UserInterface;

public static partial class BoundKeyHelper
{
    private const string ControlSymbol = "^";
    private const string ShiftSymbol = "\u21E7";

    private static bool TryGetModifierSymbols(IKeyBinding binding, out string symbols)
    {
        var control = false;
        var shift = false;
        symbols = string.Empty;

        foreach (var modifier in new[] { binding.Mod1, binding.Mod2, binding.Mod3 })
        {
            switch (modifier)
            {
                case Keyboard.Key.Unknown:
                    break;

                case Keyboard.Key.Control:
                    control = true;
                    break;

                case Keyboard.Key.Shift:
                    shift = true;
                    break;

                default:
                    return false;
            }
        }

        if (control)
            symbols += ControlSymbol;

        if (shift)
            symbols += ShiftSymbol;

        return true;
    }

    private static string? ShortBaseKeyName(Keyboard.Key key)
    {
        var name = IoCManager.Resolve<IInputManager>().GetKeyName(key);
        return name.Length > 3 ? null : name;
    }
}
