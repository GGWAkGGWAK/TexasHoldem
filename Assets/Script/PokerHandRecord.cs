using System;
using System.Collections.Generic;

[Serializable]
public sealed class PokerHandRecord
{
    public int deckSeed;
    public int strategySeed;
    public HandStartMode startMode;
    public int buttonSeat;
    public int smallBlind;
    public int bigBlind;
    public PokerSeatRecord[] seats;
    public List<PokerActionRecord> actions = new List<PokerActionRecord>();
    public string[] board;
    public bool voided;
}

[Serializable]
public sealed class PokerSeatRecord
{
    public int seat;
    public int initialChips;
    public int finalChips;
}

[Serializable]
public sealed class PokerActionRecord
{
    public int seat;
    public Street street;
    public ActionType action;
    public int paid;
    public int committed;
}
