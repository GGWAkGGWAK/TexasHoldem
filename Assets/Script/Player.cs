using UnityEngine;
using System.Collections.Generic;

public class Player : MonoBehaviour
{
    public int playerChip;
    public bool canPlay;
    public bool isMyTurn;

    public bool isAllIn;
    public int contributedThisHand = 0;
    public int contributedThisRound = 0;
    internal readonly List<CardData> HoleCards = new List<CardData>(2);
    internal float RangePressure;

    [SerializeField] private GameManager gm;

    private bool CanAct => isMyTurn && !gm.IsDealing;

    private void Awake()
    {
        gm = GameObject.Find("GameManager").GetComponent<GameManager>();
        playerChip = 3000000;
        canPlay = true;
        isMyTurn = false;
        isAllIn = false;
    }

    public void Betting(int chips)
    {
        if (gm.beforeBettingChip == 0)
            Raise(contributedThisRound + chips);
    }

    // total is the target street contribution, including any chips already posted.
    public void Raise(int total)
    {
        if (!CanAct || !gm.CanIncreaseBet(this)) return;

        int maxTotal = contributedThisRound + playerChip;
        if (total > maxTotal || (total < gm.MinimumRaiseTo && total != maxTotal)) return;

        int paid = total - contributedThisRound;
        CommitChips(paid);
        FinishAction(isAllIn ? ActionType.AllIn : (gm.beforeBettingChip == 0 ? ActionType.Bet : ActionType.Raise), paid);
    }

    public void Call()
    {
        if (!CanAct) return;

        int paid = Mathf.Min(gm.GetCallCost(this), playerChip);
        CommitChips(paid);
        FinishAction(isAllIn ? ActionType.AllIn : (paid == 0 ? ActionType.Check : ActionType.Call), paid);
    }

    public void Fold()
    {
        if (!CanAct) return;

        canPlay = false;
        FinishAction(ActionType.Fold);
    }

    public void Check()
    {
        if (!CanAct || gm.GetCallCost(this) > 0) return;

        FinishAction(ActionType.Check);
    }

    public void Allin()
    {
        if (!CanAct) return;

        if (playerChip <= gm.GetCallCost(this))
            Call();
        else
            Raise(contributedThisRound + playerChip);
    }

    private void CommitChips(int chips)
    {
        playerChip -= chips;
        contributedThisHand += chips;
        contributedThisRound += chips;
        gm.pots += chips;
        isAllIn = playerChip == 0;
    }

    private void FinishAction(ActionType action, int paid = 0)
    {
        isMyTurn = false;
        gm.RegisterAction(this, action, paid);
    }
}
