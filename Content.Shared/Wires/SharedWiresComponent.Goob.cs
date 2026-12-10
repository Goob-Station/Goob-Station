namespace Content.Shared.Wires;

public sealed partial class ClientWire
{
    /// <summary>
    /// Whether the station AI disabled this wire.
    /// </summary>
    public bool IsDigital;

    public ClientWire(int id, bool isCut, WireColor color, WireLetter letter, bool isDigital) : this(id, isCut, color, letter)
    {
        IsDigital = isDigital;
    }
}
