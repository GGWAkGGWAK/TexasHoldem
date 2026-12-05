using UnityEngine;

public enum HandStartMode { Preflop, Flop }

internal readonly struct PokerTableSetup
{
    public const int MinimumPlayers = 2;
    public const int MaximumPlayers = 10;
    public const int PracticeDepthBb = 100;

    public HandStartMode Mode { get; }
    public int PlayerCount { get; }

    public PokerTableSetup(HandStartMode mode, int playerCount)
    {
        Mode = mode;
        PlayerCount = playerCount;
    }
}

internal static class PokerSession
{
    private static PokerTableSetup? pending;

    internal static void Queue(PokerTableSetup setup) => pending = setup;

    internal static bool TryTake(out PokerTableSetup setup)
    {
        setup = pending.GetValueOrDefault();
        bool hasSetup = pending.HasValue;
        pending = null;
        return hasSetup;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => pending = null;
}
