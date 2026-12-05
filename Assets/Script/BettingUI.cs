using UnityEngine;
using UnityEngine.UI;

public class BettingUI : MonoBehaviour
{
    private GameManager gm;
    private PokerTableView tableView;
    private Button foldButton, checkButton, callButton, raiseButton, allInButton;
    private Button startButton;
    private Button resetButton;

    private void Awake()
    {
        gm = GameObject.FindGameObjectWithTag("GameManager").GetComponent<GameManager>();
        var canvas = GameObject.Find("Canvas").transform;
        tableView = canvas.GetComponent<PokerTableView>();

        foldButton = canvas.Find("폴드").GetComponent<Button>();
        checkButton = canvas.Find("체크").GetComponent<Button>();
        callButton = canvas.Find("콜").GetComponent<Button>();
        raiseButton = canvas.Find("레이즈").GetComponent<Button>();
        allInButton = canvas.Find("올인").GetComponent<Button>();
        startButton = canvas.Find("스타트")?.GetComponent<Button>();
        resetButton = canvas.Find("초기화")?.GetComponent<Button>();

        foreach (var button in new[] { foldButton, checkButton, callButton, raiseButton, allInButton })
            button.onClick.RemoveAllListeners();

        foldButton.onClick.AddListener(OnClickFold);
        checkButton.onClick.AddListener(OnClickCheck);
        callButton.onClick.AddListener(OnClickCall);
        raiseButton.onClick.AddListener(OnClickRaise);
        allInButton.onClick.AddListener(OnClickAllin);
    }

    private void Update()
    {
        var player = CurrentHumanPlayer();
        bool canAct = player != null;
        int callCost = canAct ? gm.GetCallCost(player) : 0;
        bool canIncrease = canAct && gm.CanIncreaseBet(player);
        foldButton.interactable = canAct;
        checkButton.interactable = canAct && callCost == 0;
        callButton.interactable = canAct && callCost > 0;
        raiseButton.interactable = canIncrease && player.contributedThisRound + player.playerChip >= gm.MinimumRaiseTo;
        allInButton.interactable = canAct && (canIncrease || callCost >= player.playerChip);

        if (startButton != null) startButton.interactable = gm.CanStartHand;
        if (resetButton != null) resetButton.interactable = gm.CanStartHand;
    }

    private Player CurrentHumanPlayer()
    {
        if (gm.IsDealing || gm.currentIndex < 0 || gm.currentIndex >= gm.turnOrder.Count) return null;

        var player = gm.turnOrder[gm.currentIndex];
        if (player == null || !player.isMyTurn) return null;

        var ai = player.GetComponent<AIPlayer>();
        return ai != null && ai.isActiveAndEnabled ? null : player;
    }

    public void OnClickFold() => CurrentHumanPlayer()?.Fold();
    public void OnClickCheck() => CurrentHumanPlayer()?.Check();
    public void OnClickCall() => CurrentHumanPlayer()?.Call();
    public void OnClickRaise()
    {
        var player = CurrentHumanPlayer();
        if (player != null) tableView.ToggleRaisePanel(player);
    }
    public void OnClickAllin() => CurrentHumanPlayer()?.Allin();
}
