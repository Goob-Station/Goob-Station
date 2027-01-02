namespace Content.Client.TextScreen;

public sealed partial class TextScreenSystem
{
    private long GetSecond(TextScreenTimerComponent timer)
    {
        return (_gameTiming.CurTime - timer.Target).Duration().Ticks / TimeSpan.TicksPerSecond;
    }
}
