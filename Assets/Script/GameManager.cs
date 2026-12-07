using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public enum Street { Preflop, Flop, Turn, River, Showdown }
public enum ActionType { Fold, Check, Call, Bet, Raise, AllIn }

public class GameManager : MonoBehaviour
{
    private enum HandState { Waiting, Playing, BetweenHands }

    [Header("Blinds / Pots")]
    public int smallBlind;
    public int bigBlind;
    public int pots;
    public int beforeBettingChip;
    public int beforeRaiseChip;

    [Header("Round / UI")]
    public float duration;
    public float bettingTime;
    public Text potsText;
    public Text winnerText;

    [Header("Turn / Street")]
    public List<Player> turnOrder = new List<Player>();
    public int currentIndex = -1;
    public Street currentStreet = Street.Preflop;

    [Header("Seats / Button")]
    public List<Seat> seatOrder = new List<Seat>();
    public int buttonIndex = 9;
    public int sbIndex = 0;
    public int bbIndex = 1;

    [Header("Player Management")]
    public GameObject playerPrefab;

    [Header("Flow")]
    private readonly Dictionary<Player, int> actedAtBet = new Dictionary<Player, int>();
    private HandState handState;
    private readonly System.Random seedSource = new System.Random();
    private Deck handDeck;
    private bool simulationMode;
    private PokerHandRecord handRecord;
    internal System.Random StrategyRandom { get; private set; }
    public PokerHandRecord LastHand { get; private set; }
    public float nextHandDelay = 3f;

    private DealerButton dealerButton;
    private PokerTableAudio tableAudio;
    private PotSettlement winnerSettlement;
    private string winnerHeading;
    public bool CanStartHand => handState == HandState.Waiting;
    public bool IsDealing => handDeck != null && handDeck.IsDealing;
    public bool ShowBigBlinds { get; private set; }
    public bool IsPracticeSession { get; private set; }
    public HandStartMode StartMode { get; private set; }

    public string FormatChips(int chips) => PokerBetSizing.Format(chips, bigBlind, ShowBigBlinds);

    public void ToggleChipDisplay()
    {
        ShowBigBlinds = !ShowBigBlinds;
        if (winnerText != null && winnerText.gameObject.activeSelf)
            RefreshWinnerText();
    }

    public string ExportLastHandJson() => LastHand == null ? "" : JsonUtility.ToJson(LastHand, true);

    public PokerHandRecord ReplayHandJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new System.ArgumentException("A hand record is required.", nameof(json));

        return ReplayHand(JsonUtility.FromJson<PokerHandRecord>(json));
    }

    private IEnumerator Start()
    {
        // UI hookup
        var canvas = GameObject.Find("Canvas").transform;
        potsText = canvas.Find("팟").GetComponent<Text>();
        var wObj = canvas.Find("승자표시");
        if (wObj != null) winnerText = wObj.GetComponent<Text>();
        HideWinnersUI();

        var dbObj = GameObject.Find("DealerButton");
        if (dbObj != null) dealerButton = dbObj.GetComponent<DealerButton>();
        tableAudio = GetComponent<PokerTableAudio>();

        // defaults
        smallBlind = 10000;
        bigBlind = 20000;
        duration = 180;

        yield return null;
        if (!CanStartHand) yield break;

        BuildSeatOrder();
        BuildTurnOrderBySeats();

        if (PokerSession.TryTake(out var setup))
        {
            StartPracticeSession(setup);
            yield break;
        }

        // 첫 핸드: 버튼을 10번 좌석에 "고정"(비어있어도 이동하지 않음)
        buttonIndex = Mathf.Clamp(9, 0, seatOrder.Count - 1);
        // SB/BB는 '플레이어가 있는 다음 좌석'으로 산정
        sbIndex = NextSeatWithPlayerFrom(buttonIndex);
        bbIndex = NextSeatWithPlayerFrom(sbIndex);
        TeleportDealerButton();

    }

    private void StartPracticeSession(PokerTableSetup setup)
    {
        if (setup.PlayerCount < PokerTableSetup.MinimumPlayers || setup.PlayerCount > PokerTableSetup.MaximumPlayers
            || setup.PlayerCount > seatOrder.Count || turnOrder.Count != 0
            || playerPrefab == null || playerPrefab.GetComponent<Player>() == null)
        {
            Debug.LogError("[GameManager] The selected practice table cannot be seated.");
            return;
        }

        for (int i = 0; i < setup.PlayerCount; i++)
        {
            var seat = seatOrder[i];
            var player = CreateNewPlayer(seat);
            seat.isSeated = true;
            if (i > 0) player.AddComponent<AIPlayer>();
        }

        IsPracticeSession = true;
        StartMode = setup.Mode;
        buttonIndex = seedSource.Next(setup.PlayerCount);
        ResetPracticeStacks();
        BeginNewHand();
    }

    private void ResetPracticeStacks()
    {
        int stack = bigBlind * PokerTableSetup.PracticeDepthBb;
        foreach (var seat in seatOrder)
        {
            var player = GetPlayerAtSeat(seat);
            if (player != null) player.playerChip = stack;
        }
    }

    private void Update()
    {
        if (potsText != null) potsText.text = FormatChips(pots);
    }
    
    // 새 플레이어 추가 메서드
    public void AddNewPlayerToEmptySeat()
    {
        // 빈 좌석 찾기
        Seat emptySeat = FindEmptySeat();

        if (emptySeat == null)
        {
            Debug.Log("💺 빈 좌석이 없습니다!");
            return;
        }

        // 새 플레이어 생성
        GameObject newPlayerObj = CreateNewPlayer(emptySeat);

        if (newPlayerObj != null)
        {
            Player newPlayer = newPlayerObj.GetComponent<Player>();
            Debug.Log($"🆕 새 플레이어가 {emptySeat.name}에 추가되었습니다! (칩: {newPlayer.playerChip:N0})");

            // 다음 핸드부터 참여하도록 좌석 상태 업데이트
            emptySeat.isSeated = true;
        }
    }
    public void AddNewAIPlayerToEmptySeat(AIPersonality personality = AIPersonality.Normal)
    {
        Seat emptySeat = FindEmptySeat();

        if (emptySeat == null)
        {
            Debug.Log("💺 빈 좌석이 없습니다!");
            return;
        }

        GameObject newPlayerObj = CreateNewPlayer(emptySeat);

        if (newPlayerObj != null)
        {
            Player newPlayer = newPlayerObj.GetComponent<Player>();
            AIPlayer aiComponent = newPlayerObj.AddComponent<AIPlayer>();
            aiComponent.personality = personality;

            Debug.Log($"🤖 AI 플레이어가 {emptySeat.name}에 추가되었습니다!");
            Debug.Log($"   - 성격: {personality}");
            Debug.Log($"   - 초기 칩: {newPlayer.playerChip:N0}");
        }
    }

    public void AddMultipleAIPlayers(int count, AIPersonality personality = AIPersonality.Normal)
    {
        for (int i = 0; i < count; i++)
        {
            Seat emptySeat = FindEmptySeat();
            if (emptySeat == null)
            {
                Debug.LogWarning($"💺 {i}명의 AI 플레이어만 추가되었습니다. (빈 좌석 부족)");
                break;
            }

            GameObject newPlayerObj = CreateNewPlayer(emptySeat);
            if (newPlayerObj != null)
            {
                AIPlayer aiComponent = newPlayerObj.AddComponent<AIPlayer>();
                aiComponent.personality = personality;
                emptySeat.isSeated = true;
            }
        }

        Debug.Log($"🤖 {count}명의 AI 플레이어가 추가되었습니다!");
    }

    public void AddMixedAIPlayers()
    {
        AIPersonality[] personalities = new AIPersonality[]
        {
            AIPersonality.Tight,
            AIPersonality.Normal,
            AIPersonality.Aggressive,
            AIPersonality.Loose
        };

        foreach (var personality in personalities)
        {
            Seat emptySeat = FindEmptySeat();
            if (emptySeat == null) break;

            GameObject newPlayerObj = CreateNewPlayer(emptySeat);
            if (newPlayerObj != null)
            {
                AIPlayer aiComponent = newPlayerObj.AddComponent<AIPlayer>();
                aiComponent.personality = personality;
                emptySeat.isSeated = true;
            }
        }

        Debug.Log("🤖 다양한 성격의 AI 플레이어들이 추가되었습니다!");
    }

    public void AddAIPlayerToSpecificSeat(int seatIndex, AIPersonality personality = AIPersonality.Normal)
    {
        if (IsPracticeSession) return;

        if (seatIndex < 0 || seatIndex >= seatOrder.Count)
        {
            Debug.LogError($"❌ 잘못된 좌석 인덱스: {seatIndex}");
            return;
        }

        Seat targetSeat = seatOrder[seatIndex];
        if (targetSeat == null)
        {
            Debug.LogError($"❌ 좌석 {seatIndex}을 찾을 수 없습니다!");
            return;
        }

        if (GetPlayerAtSeat(targetSeat) != null)
        {
            Debug.LogWarning($"⚠️ 좌석 {seatIndex}에는 이미 플레이어가 있습니다!");
            return;
        }

        GameObject newPlayerObj = CreateNewPlayer(targetSeat);
        if (newPlayerObj != null)
        {
            AIPlayer aiComponent = newPlayerObj.AddComponent<AIPlayer>();
            aiComponent.personality = personality;
            targetSeat.isSeated = true;

            Debug.Log($"🤖 AI 플레이어가 좌석 {seatIndex}에 추가되었습니다! (성격: {personality})");
        }
    }

    public void ChangeAIPersonality(Player targetPlayer, AIPersonality newPersonality)
    {
        AIPlayer aiComponent = targetPlayer.GetComponent<AIPlayer>();
        if (aiComponent == null)
        {
            Debug.LogError($"❌ {targetPlayer.name}은 AI 플레이어가 아닙니다!");
            return;
        }

        aiComponent.personality = newPersonality;
        Debug.Log($"🎭 {targetPlayer.name}의 성격이 {newPersonality}로 변경되었습니다!");
    }

    public void SetAIActionDelay(Player targetPlayer, float delay)
    {
        AIPlayer aiComponent = targetPlayer.GetComponent<AIPlayer>();
        if (aiComponent == null)
        {
            Debug.LogError($"❌ {targetPlayer.name}은 AI 플레이어가 아닙니다!");
            return;
        }

        aiComponent.actionDelay = delay;
        Debug.Log($"⏱️ {targetPlayer.name}의 액션 속도가 {delay}초로 변경되었습니다!");
    }

    public void PrintAllAIPlayers()
    {
        Debug.Log("═══════════════════════════════════════");
        Debug.Log("         현재 게임의 AI 플레이어 목록");
        Debug.Log("═══════════════════════════════════════");

        int aiCount = 0;
        foreach (var player in turnOrder)
        {
            AIPlayer ai = player.GetComponent<AIPlayer>();
            if (ai != null)
            {
                aiCount++;
                Debug.Log($"🤖 [{aiCount}] {player.name}");
                Debug.Log($"    - 성격: {ai.personality}");
                Debug.Log($"    - 칩: {player.playerChip:N0}");
                Debug.Log($"    - 액션 속도: {ai.actionDelay}초");
            }
        }

        if (aiCount == 0)
        {
            Debug.Log("❌ AI 플레이어가 없습니다!");
        }
        else
        {
            Debug.Log("═══════════════════════════════════════");
        }
    }
    // 빈 좌석 찾기
    private Seat FindEmptySeat()
    {
        if (IsPracticeSession) return null;

        foreach (var seat in seatOrder)
        {
            if (seat != null && !seat.isSeated)
            {
                // 해당 좌석에 플레이어가 없는지 확인
                Player existingPlayer = GetPlayerAtSeat(seat);
                if (existingPlayer == null)
                {
                    return seat;
                }
            }
        }
        return null;
    }

    // 새 플레이어 생성
    private GameObject CreateNewPlayer(Seat targetSeat)
    {
        if (playerPrefab == null)
        {
            Debug.LogError("❌ playerPrefab이 설정되지 않았습니다!");
            return null;
        }

        // 플레이어 프리팹 인스턴스 생성
        GameObject newPlayerObj = Instantiate(playerPrefab, targetSeat.transform);
        newPlayerObj.name = $"Seat {targetSeat.transform.GetSiblingIndex() + 1:00}";

        // 플레이어 컴포넌트 설정
        Player newPlayer = newPlayerObj.GetComponent<Player>();
        if (newPlayer != null)
        {
            // 플레이어 기본 설정 (playerChip은 프리팹 기본값 사용)
            newPlayer.canPlay = true;
            newPlayer.isMyTurn = false;
            newPlayer.isAllIn = false;
            newPlayer.contributedThisHand = 0;
            newPlayer.contributedThisRound = 0;

            // 좌석 연결
            newPlayerObj.transform.SetParent(targetSeat.transform);
            newPlayerObj.transform.localPosition = Vector3.zero;
            newPlayerObj.transform.localRotation = Quaternion.identity;

            // playerChip 체크
            if (newPlayer.playerChip <= 0)
            {
                Debug.LogWarning($"⚠️ 새 플레이어의 시작 칩이 0입니다. Player 프리팹의 playerChip 값을 확인해주세요!");
            }
        }

        return newPlayerObj;
    }
    // ========== 플레이어 아웃 시스템 ==========

    /// 쇼다운 후 칩이 0인 플레이어들을 아웃시키는 처리
    private void ProcessEliminatedPlayers()
    {
        List<Player> eliminatedPlayers = new List<Player>();

        foreach (var player in turnOrder.ToList())
        {
            if (player != null && player.playerChip <= 0)
            {
                eliminatedPlayers.Add(player);
            }
        }

        foreach (var player in eliminatedPlayers)
        {
            EliminatePlayer(player);
        }
    }

    /// 개별 플레이어 제거 처리
    private void EliminatePlayer(Player player)
    {
        if (player == null) return;

        Debug.Log($"🚨 {player.name}이(가) 아웃되었습니다!");

        RemovePlayerFromSeat(player);
        RemovePlayerFromTurnOrder(player);
    }

    /// 좌석에서 플레이어 제거
    private void RemovePlayerFromSeat(Player player)
    {
        if (player == null) return;

        var seat = seatOrder.FirstOrDefault(s => s != null && GetPlayerAtSeat(s) == player);
        if (seat != null)
        {
            seat.isSeated = false;
            Destroy(player.gameObject); // 플레이어 오브젝트 완전 삭제
        }
    }

    /// 턴 순서에서 플레이어 제거
    private void RemovePlayerFromTurnOrder(Player player)
    {
        if (turnOrder.Contains(player))
        {
            int playerTurnIndex = turnOrder.IndexOf(player);
            turnOrder.Remove(player);

            if (currentIndex > playerTurnIndex)
            {
                currentIndex--;
            }
            else if (currentIndex == playerTurnIndex && currentIndex >= turnOrder.Count)
            {
                currentIndex = turnOrder.Count > 0 ? 0 : -1;
            }
        }
    }

    // ========== 좌석/턴 ==========
    public void BuildSeatOrder()
    {
        seatOrder.Clear();
        var seats = new List<Seat>(FindObjectsOfType<Seat>(true));
        seats.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        seatOrder.AddRange(seats);
    }

    private static Player GetPlayerAtSeat(Seat s) => s ? s.GetComponentInChildren<Player>(true) : null;

    public void BuildTurnOrderBySeats()
    {
        turnOrder.Clear();
        foreach (var seat in seatOrder)
        {
            var p = GetPlayerAtSeat(seat);
            if (p != null) turnOrder.Add(p);
        }
        foreach (var p in turnOrder) if (p != null) p.isMyTurn = false;
    }

    private int TurnIndexFromSeatIndex(int seatIdx)
    {
        if (seatIdx < 0 || seatIdx >= seatOrder.Count) return 0;

        var seat = seatOrder[seatIdx];
        var player = GetPlayerAtSeat(seat);

        if (player == null) return 0;

        int turnIdx = turnOrder.IndexOf(player);
        return (turnIdx >= 0) ? turnIdx : 0;
    }

    // ========== 버튼 이동 ==========
    private void AdvanceButtonToNextPlayer()
    {
        int nextButton = NextSeatWithPlayerFrom(buttonIndex, requireCanPlay: false);
        if (nextButton < 0) return;

        int nextSeat = NextSeatWithPlayerFrom(nextButton, requireCanPlay: false);
        bool headsUp = nextSeat != nextButton && NextSeatWithPlayerFrom(nextSeat, requireCanPlay: false) == nextButton;
        if (headsUp && bbIndex >= 0)
        {
            // Assign the next big blind first so a surviving big blind doesn't post twice.
            int nextBigBlind = NextSeatWithPlayerFrom(bbIndex, requireCanPlay: false);
            nextButton = NextSeatWithPlayerFrom(nextBigBlind, requireCanPlay: false);
        }
        buttonIndex = nextButton;
    }

    private int NextSeatWithPlayerFrom(int from, bool requireCanPlay = true)
    {
        for (int offset = 1; offset <= seatOrder.Count; offset++)
        {
            int index = (from + offset) % seatOrder.Count;
            var player = GetPlayerAtSeat(seatOrder[index]);
            if (player != null && player.playerChip > 0 && (!requireCanPlay || player.canPlay))
                return index;
        }
        return -1;
    }

    private void TeleportDealerButton()
    {
        if (dealerButton == null) return;

        var player = (buttonIndex >= 0 && buttonIndex < seatOrder.Count) ? GetPlayerAtSeat(seatOrder[buttonIndex]) : null;
        if (player != null && player.gameObject != null)
        {
            dealerButton.TeleportTo(player.transform);
        }
    }
    // ========== 새 핸드 ==========
    public void BeginNewHand()
    {
        if (!CanStartHand) return;

        StartHand(seedSource.Next(), seedSource.Next());
    }

    private void StartHand(int deckSeed, int strategySeed)
    {
        var deck = FindObjectOfType<Deck>();
        if (deck == null) return;

        // 새로 추가된 플레이어들 포함하여 좌석/턴 순서 재스캔
        BuildSeatOrder();
        BuildTurnOrderBySeats();

        // 디버그: 현재 상태 출력
        if (!simulationMode)
            Debug.Log($"[BeginNewHand] Players: {turnOrder.Count}");

        // 최소 플레이어 수 체크
        if (turnOrder.Count == 0)
        {
            Debug.LogError($"[BeginNewHand] ❌ 게임을 시작할 수 없습니다! 플레이어 수: {turnOrder?.Count ?? 0}");
            return;
        }

        // 플레이어 상태 초기화 및 게임 종료 조건 체크
        int playersWithChips = 0;
        Player winner = null;

        for (int i = 0; i < turnOrder.Count; i++)
        {
            var p = turnOrder[i];
            if (p == null) continue;

            p.isMyTurn = false;
            p.canPlay = (p.playerChip > 0);
            p.isAllIn = false;
            p.contributedThisHand = 0;
            p.contributedThisRound = 0;
            p.HoleCards.Clear();
            p.RangePressure = 0;

            if (p.playerChip > 0)
            {
                playersWithChips++;
                winner = p;
            }
        }

        // 게임 종료 조건 체크
        if (playersWithChips <= 1)
        {
            Debug.Log($"[BeginNewHand] 🏆 게임 종료! 최종 승자: {winner?.name ?? "없음"}");
            if (winner != null)
            {
                ShowWinnersUI(new List<Player> { winner },
                    suffix: $"\n🎉 TOURNAMENT CHAMPION! 🎉\n총 상금: {winner.playerChip:N0}");
            }
            return;
        }

        if (!deck.CanDealHand(playersWithChips, out string deckError))
        {
            Debug.LogError($"[BeginNewHand] {deckError}");
            return;
        }

        handState = HandState.Playing;
        if (!simulationMode) HideWinnersUI();
        pots = 0;
        beforeBettingChip = 0;
        currentStreet = StartMode == HandStartMode.Flop ? Street.Flop : Street.Preflop;
        buttonIndex = Mathf.Clamp(buttonIndex, 0, seatOrder.Count - 1);
        if (!IsActiveSeat(buttonIndex))
            buttonIndex = NextSeatWithPlayerFrom(buttonIndex);

        sbIndex = playersWithChips == 2 ? buttonIndex : NextSeatWithPlayerFrom(buttonIndex);
        bbIndex = NextSeatWithPlayerFrom(sbIndex);
        if (!simulationMode) TeleportDealerButton();

        handDeck = deck;
        StrategyRandom = new System.Random(strategySeed);
        handRecord = new PokerHandRecord
        {
            deckSeed = deckSeed,
            strategySeed = strategySeed,
            startMode = StartMode,
            buttonSeat = buttonIndex,
            smallBlind = smallBlind,
            bigBlind = bigBlind,
            seats = CaptureSeats()
        };
        deck.PrepareForHand(deckSeed, !simulationMode, tableAudio);
        var order = BuildPreflopDealingOrder(playersWithChips == 2 ? bbIndex : sbIndex);
        if (StartMode == HandStartMode.Flop)
        {
            foreach (var player in turnOrder)
                if (player != null && player.canPlay) PostBlind(player, bigBlind);
        }
        else
            PostBlinds();

        deck.PreflopDealInOrder(order);

        if (StartMode == HandStartMode.Flop)
        {
            deck.Plop();
            StartNextBettingRound();
        }
        else
        {
            StartBettingRound(TurnIndexFromSeatIndex(FirstToActPreflopSeatIndex()));
        }
    }

    private List<Seat> BuildPreflopDealingOrder(int firstSeat)
    {
        var order = new List<Seat>();

        for (int offset = 0; offset < seatOrder.Count; offset++)
        {
            var seat = seatOrder[(firstSeat + offset) % seatOrder.Count];
            var player = GetPlayerAtSeat(seat);
            if (player != null && player.canPlay) order.Add(seat);
        }
        return order;
    }

    private void PostBlinds()
    {
        PostBlind(GetPlayerAtSeat(seatOrder[sbIndex]), smallBlind);
        PostBlind(GetPlayerAtSeat(seatOrder[bbIndex]), bigBlind);
        beforeBettingChip = bigBlind;
    }

    private void PostBlind(Player player, int blind)
    {
        int posted = Mathf.Min(blind, player.playerChip);
        player.playerChip -= posted;
        player.contributedThisHand = posted;
        player.contributedThisRound = posted;
        player.isAllIn = player.playerChip == 0;
        pots += posted;
    }

    private bool IsActiveSeat(int index)
    {
        var player = GetPlayerAtSeat(seatOrder[index]);
        return player != null && player.canPlay && player.playerChip > 0;
    }

    public bool IsInPosition(Player player)
    {
        for (int offset = 0; offset < seatOrder.Count; offset++)
        {
            int index = (buttonIndex - offset + seatOrder.Count) % seatOrder.Count;
            if (IsActiveSeat(index))
                return GetPlayerAtSeat(seatOrder[index]) == player;
        }

        return false;
    }

    private int FirstToActPreflopSeatIndex() => NextSeatWithPlayerFrom(bbIndex);

    public int MinimumRaiseIncrement => Mathf.Max(bigBlind, beforeRaiseChip);
    public int MinimumRaiseTo => beforeBettingChip + MinimumRaiseIncrement;

    internal int PreflopChartPosition(Player player)
    {
        if (handRecord == null) return -1;

        int seat = seatOrder.IndexOf(player.GetComponentInParent<Seat>());
        if (seat == sbIndex || seat == bbIndex) return -1;

        var fundedSeats = handRecord.seats.Where(entry => entry.initialChips > 0).ToArray();
        int button = System.Array.FindIndex(fundedSeats, entry => entry.seat == buttonIndex);
        int actor = System.Array.FindIndex(fundedSeats, entry => entry.seat == seat);
        if (button < 0 || actor < 0) return -1;

        // Count back from BU so CO, HJ and MP keep their meaning at shorter tables.
        return (button - actor + fundedSeats.Length) % fundedSeats.Length;
    }

    internal bool TryGetChartSpot(Player player, out Player threeBettor, out int openSize)
    {
        threeBettor = null;
        openSize = 0;
        if (handRecord == null) return false;

        int actorSeat = seatOrder.IndexOf(player.GetComponentInParent<Seat>());
        int currentWager = bigBlind;
        foreach (var action in handRecord.actions)
        {
            if (action.street != Street.Preflop) return false;
            if (action.action == ActionType.Fold) continue;
            if (action.committed <= currentWager) return false; // Limp, call or check.
            if (openSize == 0)
            {
                if (action.seat != actorSeat || action.action != ActionType.Raise) return false;
                openSize = action.committed;
            }
            else
            {
                if (threeBettor != null || action.action != ActionType.Raise) return false;
                threeBettor = GetPlayerAtSeat(seatOrder[action.seat]);
                if (threeBettor == null || !threeBettor.canPlay) return false;
            }
            currentWager = action.committed;
        }
        return openSize == 0 || threeBettor != null;
    }

    public Player BigBlindPlayer => bbIndex >= 0 && bbIndex < seatOrder.Count
        ? GetPlayerAtSeat(seatOrder[bbIndex])
        : null;

    public int GetCallCost(Player player)
    {
        int target = beforeBettingChip;
        if (PlayersWithChipsCount() == 1)
        {
            // A lone stack only needs to match the chips opponents actually posted.
            target = 0;
            foreach (var opponent in turnOrder)
                if (opponent != null && opponent != player && opponent.canPlay)
                    target = Mathf.Max(target, opponent.contributedThisRound);
        }

        return Mathf.Max(0, target - player.contributedThisRound);
    }

    public bool CanIncreaseBet(Player player)
    {
        return player.playerChip > GetCallCost(player)
            && turnOrder.Any(opponent => opponent != null && opponent != player && opponent.canPlay
                && opponent.playerChip > 0 && opponent.contributedThisRound + opponent.playerChip > beforeBettingChip)
            && (!actedAtBet.TryGetValue(player, out int lastBet)
                || beforeBettingChip - lastBet >= MinimumRaiseIncrement);
    }

    public void StartBettingRound(int firstTurnIndex)
    {
        if (currentStreet != Street.Preflop)
        {
            beforeBettingChip = 0;
            foreach (var player in turnOrder)
                if (player != null)
                {
                    player.contributedThisRound = 0;
                    player.RangePressure *= 0.65f;
                }
        }

        beforeRaiseChip = bigBlind;
        actedAtBet.Clear();
        ContinueBettingFrom(firstTurnIndex);
    }

    public int ActivePlayersCount()
    {
        int cnt = 0;
        foreach (var p in turnOrder)
        {
            if (p != null && p.canPlay)
                cnt++;
        }
        return cnt;
    }

    public int PlayersWithChipsCount()
    {
        int cnt = 0;
        foreach (var p in turnOrder)
        {
            if (p != null && p.canPlay && p.playerChip > 0)
                cnt++;
        }
        return cnt;
    }

    internal void RegisterAction(Player actor, ActionType action, int paid)
    {
        if (!simulationMode) tableAudio?.PlayAction(action);
        int increase = actor.contributedThisRound - beforeBettingChip;
        handRecord.actions.Add(new PokerActionRecord
        {
            seat = seatOrder.IndexOf(actor.GetComponentInParent<Seat>()),
            street = currentStreet,
            action = action,
            paid = paid,
            committed = actor.contributedThisRound
        });
        if (increase > 0)
        {
            float potAfterCall = Mathf.Max(bigBlind, pots - increase);
            actor.RangePressure = Mathf.Max(actor.RangePressure, Mathf.Clamp01(increase / potAfterCall));
            if (increase >= MinimumRaiseIncrement)
                beforeRaiseChip = increase;
            beforeBettingChip = actor.contributedThisRound;
        }

        actedAtBet[actor] = beforeBettingChip;
        if (ActivePlayersCount() == 1)
        {
            WinByAllFold();
            return;
        }

        NextTurnFrom(actor);
    }

    public void NextTurnFrom(Player actor)
    {
        ContinueBettingFrom(turnOrder.IndexOf(actor) + 1);
    }

    private void ContinueBettingFrom(int firstIndex)
    {
        foreach (var player in turnOrder)
            if (player != null)
                player.isMyTurn = false;

        int playersWithChips = PlayersWithChipsCount();
        for (int offset = 0; offset < turnOrder.Count; offset++)
        {
            int index = (firstIndex + offset) % turnOrder.Count;
            var player = turnOrder[index];
            if (player == null || !player.canPlay || player.playerChip == 0)
                continue;

            bool owesChips = GetCallCost(player) > 0;
            if (owesChips || (playersWithChips > 1 && !actedAtBet.ContainsKey(player)))
            {
                currentIndex = index;
                player.isMyTurn = true;
                UpdateHoleCardVisibility(player);
                return;
            }
        }

        currentIndex = -1;
        AdvanceStreet();
    }

    public void HandleFoldAndPassTurn(Player actor)
    {
        if (turnOrder.Count == 0) return;

        int removedIndex = turnOrder.IndexOf(actor);
        if (removedIndex < 0) removedIndex = currentIndex;

        actor.isMyTurn = false;
        turnOrder.RemoveAt(removedIndex);

        if (ActivePlayersCount() <= 1)
        {
            WinByAllFold();
            return;
        }

        currentIndex = removedIndex % turnOrder.Count;

        for (int step = 0; step < turnOrder.Count; step++)
        {
            int next = (currentIndex + step) % turnOrder.Count;
            var cand = turnOrder[next];
            if (cand != null && cand.canPlay && cand.playerChip > 0)
            {
                foreach (var p in turnOrder) if (p != null) p.isMyTurn = false;
                currentIndex = next;
                cand.isMyTurn = true;
                return;
            }
        }
    }

    // ========== 스트리트 전환 ==========
    public void AdvanceStreet()
    {
        var deck = handDeck;

        if (PlayersWithChipsCount() <= 1)
        {
            HandleAllInSituation(deck);
            return;
        }

        // 일반적인 스트리트 진행
        switch (currentStreet)
        {
            case Street.Preflop:
                currentStreet = Street.Flop;
                deck.Plop();
                StartNextBettingRound();
                break;

            case Street.Flop:
                currentStreet = Street.Turn;
                deck.Turn();
                StartNextBettingRound();
                break;

            case Street.Turn:
                currentStreet = Street.River;
                deck.River();
                StartNextBettingRound();
                break;

            case Street.River:
                ResolveShowdown();
                break;

            default:
                break;
        }
    }

    private void HandleAllInSituation(Deck deck)
    {
        switch (currentStreet)
        {
            case Street.Preflop:
                deck.Plop();
                deck.Turn();
                deck.River();
                currentStreet = Street.River;
                break;

            case Street.Flop:
                deck.Turn();
                deck.River();
                currentStreet = Street.River;
                break;

            case Street.Turn:
                deck.River();
                currentStreet = Street.River;
                break;

            case Street.River:
                break;
        }
        if (IsDealing)
            StartCoroutine(ResolveAfterDealing());
        else
            ResolveShowdown();
    }

    private IEnumerator ResolveAfterDealing()
    {
        while (IsDealing) yield return null;
        ResolveShowdown();
    }

    private void StartNextBettingRound()
    {
        // The first live seat left of the button acts first; heads-up this is the BB.
        int firstIdx = TurnIndexFromSeatIndex(NextSeatWithPlayerFrom(buttonIndex));
        StartBettingRound(firstIdx);
    }

    // ========== 쇼다운/올폴드 ==========
    private void ResolveShowdown()
    {
        if (handState != HandState.Playing) return;

        List<CardData> board5 = handDeck.GetBoardCardData();
        handState = HandState.BetweenHands;
        currentStreet = Street.Showdown;
        currentIndex = -1;

        if (board5.Count != 5 || turnOrder.Any(p => p != null && p.canPlay
            && p.HoleCards.Count != 2))
        {
            foreach (var player in turnOrder)
                if (player != null)
                    player.playerChip += player.contributedThisHand;

            pots = 0;
            Debug.LogError("[GameManager] 카드가 부족해 핸드를 무효 처리하고 칩을 반환했습니다.");
            CompleteHand(new List<Player>(), "\nHand voided. Chips returned.", true);
            return;
        }

        var allPots = SidePot.BuildPots(turnOrder);
        var clockwise = new List<Player>(turnOrder.Count);
        for (int offset = 1; offset <= seatOrder.Count; offset++)
        {
            var player = GetPlayerAtSeat(seatOrder[(buttonIndex + offset) % seatOrder.Count]);
            if (player != null && turnOrder.Contains(player))
                clockwise.Add(player);
        }
        var settlement = SidePot.DistributeAllPots(allPots, board5, clockwise, out var winners);
        pots = 0;
        if (!simulationMode) handDeck.UpdateHoleCardVisibility(null, true);
        CompleteHand(winners, "", settlement: settlement);
    }

    private void WinByAllFold()
    {
        if (handState != HandState.Playing) return;

        handState = HandState.BetweenHands;
        currentIndex = -1;
        var alive = new List<Player>();
        foreach (var p in turnOrder)
            if (p != null && p.canPlay) alive.Add(p);

        if (alive.Count == 1)
        {
            var settlement = new PotSettlement { PaidChips = pots };
            settlement.Lines.Add(("Pot: ", new List<(string, int)> { (alive[0].name, pots) }, 0));
            alive[0].playerChip += pots;
            this.pots = 0;
            CompleteHand(alive, " (All Fold)", settlement: settlement);
        }
        else
        {
            CompleteHand(new List<Player>(), "", true);
        }
    }

    private void UpdateHoleCardVisibility(Player actor)
    {
        if (simulationMode) return;

        Player viewer = null;
        foreach (var player in turnOrder)
        {
            if (player == null || !IsHuman(player)) continue;
            if (viewer != null)
            {
                viewer = IsHuman(actor) ? actor : null;
                break;
            }
            viewer = player;
        }
        handDeck.UpdateHoleCardVisibility(viewer, false);
    }

    private static bool IsHuman(Player player)
    {
        var ai = player.GetComponent<AIPlayer>();
        return ai == null || !ai.isActiveAndEnabled;
    }

    private PokerSeatRecord[] CaptureSeats()
    {
        var seats = new List<PokerSeatRecord>();
        for (int i = 0; i < seatOrder.Count; i++)
        {
            var player = GetPlayerAtSeat(seatOrder[i]);
            if (player != null)
                seats.Add(new PokerSeatRecord { seat = i, initialChips = player.playerChip });
        }
        return seats.ToArray();
    }

    private void CompleteHand(List<Player> winners, string summary, bool voided = false, PotSettlement settlement = null)
    {
        foreach (var seat in handRecord.seats)
            seat.finalChips = GetPlayerAtSeat(seatOrder[seat.seat]).playerChip;
        handRecord.board = handDeck.GetBoardCardData().ConvertAll(c => $"{c.cardShape}:{c.cardNumber}").ToArray();
        handRecord.voided = voided;
        LastHand = handRecord;

        if (simulationMode) return;
        if (!voided) tableAudio?.PlayAward();
        ShowWinnersUI(winners, summary, settlement);
        if (!IsPracticeSession) ProcessEliminatedPlayers();
        StartCoroutine(Co_NextHandAfterDelay(nextHandDelay));
    }

    public PokerHandRecord[] SimulateHands(int count, int seed, bool useAi = false)
    {
        if (count <= 0) throw new System.ArgumentOutOfRangeException(nameof(count));

        return WithSimulationTable(initialSeats =>
        {
            var random = new System.Random(seed);
            var hands = new PokerHandRecord[count];
            var funded = initialSeats.Where(seat => seat.initialChips > 0).ToArray();
            for (int i = 0; i < count; i++)
            {
                RestoreStacks(initialSeats);
                buttonIndex = funded[i % funded.Length].seat;
                StartHand(random.Next(), random.Next());
                for (int action = 0; handState == HandState.Playing; action++)
                {
                    if (action >= 512) throw new System.InvalidOperationException("Hand exceeded 512 actions.");
                    var actor = turnOrder[currentIndex];
                    int recordedActions = handRecord.actions.Count;
                    var bot = useAi ? actor.GetComponent<AIPlayer>() : null;
                    if (bot != null)
                        bot.PlaySimulationTurn(this, handDeck);
                    else
                        PlayBaselineTurn(actor);
                    if (handRecord.actions.Count != recordedActions + 1)
                        throw new System.InvalidOperationException("Simulation action was not accepted.");
                }
                hands[i] = CheckedSimulationResult(initialSeats);
            }
            return hands;
        });
    }

    public PokerHandRecord ReplayHand(PokerHandRecord record)
    {
        if (record == null) throw new System.ArgumentNullException(nameof(record));
        if (record.seats == null || record.actions == null || record.voided
            || record.smallBlind <= 0 || record.bigBlind < record.smallBlind
            || (record.startMode != HandStartMode.Preflop && record.startMode != HandStartMode.Flop))
            throw new System.ArgumentException("The hand record is incomplete or invalid.", nameof(record));

        return WithSimulationTable(initialSeats =>
        {
            if (!initialSeats.Select(seat => seat.seat).SequenceEqual(record.seats.Select(seat => seat.seat)))
                throw new System.InvalidOperationException("Replay requires the same occupied seats.");

            RestoreStacks(record.seats);
            buttonIndex = record.buttonSeat;
            smallBlind = record.smallBlind;
            bigBlind = record.bigBlind;
            StartMode = record.startMode;
            StartHand(record.deckSeed, record.strategySeed);
            foreach (var action in record.actions)
            {
                var actor = GetPlayerAtSeat(seatOrder[action.seat]);
                if (handState != HandState.Playing || !actor.isMyTurn || currentStreet != action.street)
                    throw new System.InvalidOperationException("Recorded action does not match the current turn.");

                switch (action.action)
                {
                    case ActionType.Fold: actor.Fold(); break;
                    case ActionType.Check: actor.Check(); break;
                    case ActionType.Call: actor.Call(); break;
                    case ActionType.Bet:
                    case ActionType.Raise: actor.Raise(action.committed); break;
                    case ActionType.AllIn: actor.Allin(); break;
                }
            }

            var result = CheckedSimulationResult(record.seats);
            if (JsonUtility.ToJson(result) != JsonUtility.ToJson(record))
                throw new System.InvalidOperationException("Replay diverged from the recorded hand.");
            return result;
        });
    }

    private T WithSimulationTable<T>(System.Func<PokerSeatRecord[], T> run)
    {
        if (!CanStartHand || LastHand != null)
            throw new System.InvalidOperationException("Load a fresh table before running a simulation.");

        BuildSeatOrder();
        BuildTurnOrderBySeats();
        var seats = CaptureSeats();
        if (seats.Count(seat => seat.initialChips > 0) < 2)
            throw new System.InvalidOperationException("At least two funded seats are required.");

        int initialButton = buttonIndex, initialSb = sbIndex, initialBb = bbIndex;
        int initialSmallBlind = smallBlind, initialBigBlind = bigBlind;
        HandStartMode initialMode = StartMode;
        simulationMode = true;
        try
        {
            return run(seats);
        }
        finally
        {
            RestoreStacks(seats);
            foreach (var player in turnOrder)
            {
                player.isMyTurn = false;
                player.canPlay = player.playerChip > 0;
                player.isAllIn = false;
                player.contributedThisHand = player.contributedThisRound = 0;
                player.HoleCards.Clear();
                player.RangePressure = 0;
            }
            buttonIndex = initialButton;
            sbIndex = initialSb;
            bbIndex = initialBb;
            smallBlind = initialSmallBlind;
            bigBlind = initialBigBlind;
            StartMode = initialMode;
            currentIndex = -1;
            currentStreet = Street.Preflop;
            beforeBettingChip = beforeRaiseChip = pots = 0;
            actedAtBet.Clear();
            LastHand = handRecord = null;
            handState = HandState.Waiting;
            simulationMode = false;
        }
    }

    private void RestoreStacks(PokerSeatRecord[] seats)
    {
        foreach (var seat in seats)
            GetPlayerAtSeat(seatOrder[seat.seat]).playerChip = seat.initialChips;
    }

    private PokerHandRecord CheckedSimulationResult(PokerSeatRecord[] seats)
    {
        if (handState != HandState.BetweenHands || LastHand == null || LastHand.voided || pots != 0
            || seats.Sum(seat => (long)seat.initialChips) != LastHand.seats.Sum(seat => (long)seat.finalChips))
            throw new System.InvalidOperationException(
                $"Hand failed validation. Deck seed {handRecord?.deckSeed}, strategy seed {handRecord?.strategySeed}.");
        return LastHand;
    }

    private void PlayBaselineTurn(Player actor)
    {
        double roll = StrategyRandom.NextDouble();
        int call = GetCallCost(actor);
        if (CanIncreaseBet(actor) && roll < 0.14)
        {
            int max = actor.contributedThisRound + actor.playerChip;
            actor.Raise(roll < 0.02 ? max : Mathf.Min(max, MinimumRaiseTo));
        }
        else if (call > 0 && roll < 0.26)
            actor.Fold();
        else
            actor.Call();
    }

    private IEnumerator Co_NextHandAfterDelay(float sec)
    {
        yield return new WaitForSeconds(sec);

        BuildSeatOrder();
        if (IsPracticeSession) ResetPracticeStacks();
        AdvanceButtonToNextPlayer();
        handState = HandState.Waiting;
        BeginNewHand();
    }

    // ========== WinnerText ==========
    private void ShowWinnersUI(List<Player> winners, string suffix, PotSettlement settlement = null)
    {
        if (winnerText == null) return;

        string names = string.Join(", ", winners.ConvertAll(w => w.name));
        winnerHeading = (winners.Count == 0 ? "No Winner" : names) + suffix;
        winnerSettlement = settlement;
        RefreshWinnerText();
        winnerText.gameObject.SetActive(true);
    }

    private void RefreshWinnerText()
    {
        winnerText.text = winnerHeading + (winnerSettlement == null ? "" : "\n" + winnerSettlement.Format(FormatChips));
    }

    private void HideWinnersUI()
    {
        if (winnerText != null)
            winnerText.gameObject.SetActive(false);
    }
}
