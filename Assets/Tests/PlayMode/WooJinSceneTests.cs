using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class WooJinSceneTests
{
    private Component game;
    private Button start;
    private Button reset;
    private Button addPlayer;
    private Button fold;
    private Button check;
    private Button call;
    private Text winner;

    [UnitySetUp]
    public IEnumerator LoadScene()
    {
        yield return SceneManager.LoadSceneAsync("WooJinScene", LoadSceneMode.Single);
        yield return null;
        yield return null;

        game = GameObject.FindWithTag("GameManager").GetComponent("GameManager");
        Assert.That(game, Is.Not.Null);
        SetDealAnimation(false);
        start = CanvasControl<Button>("스타트");
        reset = CanvasControl<Button>("초기화");
        addPlayer = CanvasControl<Button>("추가");
        fold = CanvasControl<Button>("폴드");
        check = CanvasControl<Button>("체크");
        call = CanvasControl<Button>("콜");
        winner = CanvasControl<Text>("승자표시");
    }

    [UnityTest]
    public IEnumerator LiveHandRejectsManualRestartAndAiTurnInput()
    {
        addPlayer.onClick.Invoke();
        // Seat 2 is the big blind. Keep the two-player opening order deterministic.
        var addAi = game.GetType().GetMethod("AddNewAIPlayerToEmptySeat");
        addAi.Invoke(game, new[] { addAi.GetParameters()[0].DefaultValue });
        var ai = GameObject.Find("Table").GetComponentsInChildren<MonoBehaviour>()
            .Single(behaviour => behaviour.GetType().Name == "AIPlayer");
        ai.GetType().GetField("actionDelay").SetValue(ai, 2f);

        Assert.That(start.interactable, Is.True);
        Assert.That(reset.interactable, Is.True);
        start.onClick.Invoke();
        yield return null;

        var players = Players();
        Assert.That(players, Has.Length.EqualTo(2));
        var originalCards = players.SelectMany(HoleCards).ToArray();
        Assert.That(originalCards, Has.Length.EqualTo(4));
        var originalStacks = players.Select(Stack).ToArray();
        int blindPot = Pot();
        Assert.That(blindPot, Is.EqualTo(Field<int>(game, "smallBlind") + Field<int>(game, "bigBlind")));
        Assert.That(start.interactable, Is.False);
        Assert.That(reset.interactable, Is.False);
        Assert.That(call.interactable, Is.True);

        // Invoke the serialized callbacks directly as well as checking their disabled UI.
        start.onClick.Invoke();
        reset.onClick.Invoke();
        yield return null;
        Assert.That(Pot(), Is.EqualTo(blindPot));
        Assert.That(players.Select(Stack), Is.EqualTo(originalStacks));
        Assert.That(players.SelectMany(HoleCards), Is.EqualTo(originalCards));

        call.onClick.Invoke();
        yield return null;
        var aiPlayer = ai.GetComponent("Player");
        Assert.That(Field<bool>(aiPlayer, "isMyTurn"), Is.True);
        Assert.That(fold.interactable, Is.False);
        Assert.That(check.interactable, Is.False);
        Assert.That(call.interactable, Is.False);
        Assert.That(HoleCards(aiPlayer).All(card => !card.transform.GetChild(0).GetComponent<SpriteRenderer>().enabled), Is.True);
        Assert.That(HoleCards(players[0]).All(card => card.transform.GetChild(0).GetComponent<SpriteRenderer>().enabled), Is.True);
        int calledPot = Pot();
        fold.onClick.Invoke();
        Assert.That(Field<bool>(aiPlayer, "canPlay"), Is.True);
        Assert.That(Pot(), Is.EqualTo(calledPot));

        yield return WaitFor(() => fold.interactable, "AI should act and return control to the human player.");
        fold.onClick.Invoke();
        yield return null;
        Assert.That(winner.gameObject.activeSelf, Is.True);
        Assert.That(winner.text, Does.Contain("All Fold"));
        Assert.That(Pot(), Is.Zero);
        Assert.That(start.interactable, Is.False);
        Assert.That(reset.interactable, Is.False);

        start.onClick.Invoke();
        reset.onClick.Invoke();
        Assert.That(Pot(), Is.Zero);

        yield return WaitFor(() => Pot() == blindPot && !winner.gameObject.activeSelf,
            "Exactly one automatic hand should post a new pair of blinds.");
        yield return null;
        Assert.That(Pot(), Is.EqualTo(blindPot));
        Assert.That(Players().SelectMany(HoleCards).Count(), Is.EqualTo(4));
        Assert.That(originalCards.All(card => card == null), Is.True);
        Assert.That(Players().Sum(Stack) + Pot(), Is.EqualTo(originalStacks.Sum() + blindPot));
    }

    [UnityTest]
    public IEnumerator CheckingThroughShowdownDealsFiveBoardCardsAndConservesChips()
    {
        addPlayer.onClick.Invoke();
        addPlayer.onClick.Invoke();
        start.onClick.Invoke();
        yield return null;

        var players = Players();
        Assert.That(players, Has.Length.EqualTo(2));
        int totalChips = players.Sum(Stack) + Pot();
        Assert.That(players.SelectMany(HoleCards).Count(), Is.EqualTo(4));
        Assert.That(BoardCount(), Is.Zero);
        Assert.That(call.interactable, Is.True);
        Assert.That(check.interactable, Is.False);

        call.onClick.Invoke();
        check.onClick.Invoke();
        Assert.That(BoardCount(), Is.EqualTo(3));

        check.onClick.Invoke();
        check.onClick.Invoke();
        Assert.That(BoardCount(), Is.EqualTo(4));

        check.onClick.Invoke();
        check.onClick.Invoke();
        Assert.That(BoardCount(), Is.EqualTo(5));

        check.onClick.Invoke();
        check.onClick.Invoke();
        Assert.That(winner.gameObject.activeSelf, Is.True);
        Assert.That(winner.text, Does.Contain("Main pot"));
        Assert.That(Pot(), Is.Zero);
        Assert.That(players.Sum(Stack), Is.EqualTo(totalChips));
    }

    [Test]
    public void RaiseSliderReachesBothEndpointsAndUnitsPreserveExactRaise()
    {
        var players = AddSeats(2);
        start.onClick.Invoke();
        CanvasControl<Button>("레이즈").onClick.Invoke();

        var slider = GameObject.Find("RaiseSlider").GetComponent<Slider>();
        var input = GameObject.Find("Raise Amount Input").GetComponent<InputField>();
        Assert.That(slider.direction, Is.EqualTo(Slider.Direction.RightToLeft));
        Assert.That(Quaternion.Angle(slider.transform.localRotation, Quaternion.identity), Is.LessThan(0.01f));
        Assert.That(GameObject.Find("Minimum Raise").GetComponent<RectTransform>().anchoredPosition.x, Is.Positive);
        Assert.That(GameObject.Find("Maximum Raise").GetComponent<RectTransform>().anchoredPosition.x, Is.Negative);
        int startingStack = Stack(players[0]) + Field<int>(players[0], "contributedThisRound");
        slider.value = 1;
        Assert.That(input.text, Is.EqualTo(startingStack.ToString()));
        slider.value = 0;
        Assert.That(input.text, Is.EqualTo("40000"));

        GameObject.Find("Raise Preset 2").GetComponent<Button>().onClick.Invoke();
        Assert.That(input.text, Is.EqualTo("60000"));
        CanvasControl<Button>("Chip Display").onClick.Invoke();
        Assert.That(input.text, Is.EqualTo("3"));
        CanvasControl<Button>("Chip Display").onClick.Invoke();
        Assert.That(input.text, Is.EqualTo("60000"));
        CanvasControl<Button>("Chip Display").onClick.Invoke();
        input.text = 3.125m.ToString(System.Globalization.CultureInfo.CurrentCulture);
        GameObject.Find("Confirm Raise").GetComponent<Button>().onClick.Invoke();
        Assert.That(Field<int>(players[0], "contributedThisRound"), Is.EqualTo(62500));
        Assert.That(Stack(players[0]), Is.EqualTo(startingStack - 62500));
    }

    [Test]
    public void FlopRaisePresetsUsePotAfterCallAndDisableIllegalSizes()
    {
        AddSeats(2);
        start.onClick.Invoke();
        call.onClick.Invoke();
        check.onClick.Invoke();
        Invoke(Players()[1], "Raise", 40000);
        CanvasControl<Button>("레이즈").onClick.Invoke();

        var half = GameObject.Find("Raise Preset 1").GetComponent<Button>();
        Assert.That(half.interactable, Is.True);
        Assert.That(GameObject.Find("Raise Preset 4").GetComponent<Button>().interactable, Is.False);
        half.onClick.Invoke();
        Assert.That(GameObject.Find("Raise Amount Input").GetComponent<InputField>().text, Is.EqualTo("100000"));
    }

    [UnityTest]
    public IEnumerator DealAnimationBlocksActionsUntilCardsArrive()
    {
        SetDealAnimation(true);
        AddSeats(2);
        start.onClick.Invoke();

        Assert.That(IsDealing(), Is.True);
        int blinds = Pot();
        call.onClick.Invoke();
        Assert.That(Pot(), Is.EqualTo(blinds));
        yield return WaitFor(() => !IsDealing(), "All four hole cards should reach their seats.");
        Assert.That(Players().SelectMany(HoleCards).Count(), Is.EqualTo(4));

        call.onClick.Invoke();
        check.onClick.Invoke();
        Assert.That(IsDealing(), Is.True);
        int flopPot = Pot();
        CanvasControl<Button>("올인").onClick.Invoke();
        Assert.That(Pot(), Is.EqualTo(flopPot));
        yield return WaitFor(() => !IsDealing(), "Flop cards should finish dealing.");
        Assert.That(BoardCount(), Is.EqualTo(3));
    }

    private void SetDealAnimation(bool enabled)
    {
        var deck = GameObject.Find("Deck").GetComponent("Deck");
        deck.GetType().GetField("animateDealing", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(deck, enabled);
    }

    private bool IsDealing() => (bool)game.GetType().GetProperty("IsDealing").GetValue(game);

    [UnityTest]
    public IEnumerator MenuStartsHeadsUpFromPreflopAndCanReturnToModeSelection()
    {
        yield return OpenPracticeTable("Preflop Mode", 2);

        var players = Players();
        int bigBlind = Field<int>(game, "bigBlind");
        int smallBlind = Field<int>(game, "smallBlind");
        Assert.That(players, Has.Length.EqualTo(2));
        Assert.That(players.Count(player => player.GetComponent("AIPlayer") != null), Is.EqualTo(1));
        Assert.That(Field<object>(game, "currentStreet").ToString(), Is.EqualTo("Preflop"));
        int button = Field<int>(game, "buttonIndex");
        int bigBlindSeat = 1 - button;
        yield return WaitFor(() => DealerMarkerIsInFrontOf(button),
            "The dealer marker should appear on the felt in front of the button seat.");
        Assert.That(Field<int>(game, "sbIndex"), Is.EqualTo(button));
        Assert.That(Field<int>(game, "bbIndex"), Is.EqualTo(bigBlindSeat));
        Assert.That(Field<bool>(players[button], "isMyTurn"), Is.True);
        Assert.That(players.Sum(Stack) + Pot(), Is.EqualTo(200 * bigBlind));
        Assert.That(Pot(), Is.EqualTo(smallBlind + bigBlind));
        Assert.That(BoardCount(), Is.Zero);

        SetField(game, "nextHandDelay", 0f);
        Invoke(players[button], "Call");
        Invoke(players[bigBlindSeat], "Check");
        foreach (string street in new[] { "Flop", "Turn", "River" })
        {
            Assert.That(Field<object>(game, "currentStreet").ToString(), Is.EqualTo(street));
            Assert.That(Field<bool>(players[bigBlindSeat], "isMyTurn"), Is.True);
            Invoke(players[bigBlindSeat], "Check");
            Assert.That(Field<bool>(players[button], "isMyTurn"), Is.True);
            Invoke(players[button], "Check");
        }

        yield return WaitFor(() => Pot() == smallBlind + bigBlind && Field<int>(game, "buttonIndex") == bigBlindSeat,
            "Heads-up positions should swap for the next hand.");
        Assert.That(Field<int>(game, "sbIndex"), Is.EqualTo(bigBlindSeat));
        Assert.That(Field<int>(game, "bbIndex"), Is.EqualTo(button));
        Assert.That(Field<bool>(players[bigBlindSeat], "isMyTurn"), Is.True);
        yield return WaitFor(() => DealerMarkerIsInFrontOf(bigBlindSeat),
            "The dealer marker should move to the new button seat.");

        GameObject.Find("Mode Menu").GetComponent<Button>().onClick.Invoke();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "StartScene"
            && GameObject.Find("Preflop Mode") != null, "Menu should return to the first setup step.");
    }

    [UnityTest]
    public IEnumerator MenuStartsFourWayFromFlopAndResetsDepthForNextHand()
    {
        yield return OpenPracticeTable("Flop Mode", 4);

        var players = Players();
        int bigBlind = Field<int>(game, "bigBlind");
        Assert.That(players, Has.Length.EqualTo(4));
        Assert.That(players.Count(player => player.GetComponent("AIPlayer") != null), Is.EqualTo(3));
        Assert.That(Field<object>(game, "currentStreet").ToString(), Is.EqualTo("Flop"));
        int firstButton = Field<int>(game, "buttonIndex");
        int nextButton = (firstButton + 1) % 4;
        Assert.That(Field<int>(game, "currentIndex"), Is.EqualTo(nextButton));
        Assert.That(Field<int>(game, "sbIndex"), Is.EqualTo(nextButton));
        Assert.That(Field<int>(game, "bbIndex"), Is.EqualTo((firstButton + 2) % 4));
        Assert.That(Field<int>(game, "beforeBettingChip"), Is.Zero);
        Assert.That(Pot(), Is.EqualTo(4 * bigBlind));
        Assert.That(BoardCount(), Is.EqualTo(3));
        Assert.That(players.Select(Stack), Is.All.EqualTo(99 * bigBlind));
        Assert.That(players.Select(player => Field<int>(player, "contributedThisRound")), Is.All.Zero);
        Assert.That(players.Select(player => Field<int>(player, "contributedThisHand")), Is.All.EqualTo(bigBlind));

        SetField(game, "nextHandDelay", 0f);
        for (int i = 0; i < 3; i++)
            Invoke(players[Field<int>(game, "currentIndex")], "Fold");
        Assert.That(Pot(), Is.Zero);
        var record = game.GetType().GetProperty("LastHand").GetValue(game);
        Assert.That(record.GetType().GetField("startMode").GetValue(record).ToString(), Is.EqualTo("Flop"));

        yield return WaitFor(() => Pot() == 4 * bigBlind && Field<int>(game, "buttonIndex") == nextButton,
            "The next practice hand should keep the mode and rotate the button.");
        Assert.That(Field<int>(game, "sbIndex"), Is.EqualTo((nextButton + 1) % 4));
        Assert.That(Field<int>(game, "bbIndex"), Is.EqualTo((nextButton + 2) % 4));
        Assert.That(Players().Select(Stack), Is.All.EqualTo(99 * bigBlind));
        Assert.That(Field<object>(game, "currentStreet").ToString(), Is.EqualTo("Flop"));
    }

    private bool DealerMarkerIsInFrontOf(int seatIndex)
    {
        var marker = GameObject.Find("Dealer Marker");
        if (marker == null) return false;

        var seat = Field<IEnumerable>(game, "seatOrder").Cast<Component>().ElementAt(seatIndex);
        var expected = Vector3.Lerp(seat.transform.position + Vector3.right * 0.45f,
            GameObject.Find("Table").transform.position, 0.32f);
        Vector2 target = Camera.main.WorldToScreenPoint(expected);
        Vector2 actual = RectTransformUtility.WorldToScreenPoint(null, marker.transform.position);
        return Vector2.Distance(actual, target) < 2;
    }

    private IEnumerator OpenPracticeTable(string mode, int count)
    {
        yield return SceneManager.LoadSceneAsync("StartScene", LoadSceneMode.Single);
        yield return WaitFor(() => GameObject.Find(mode) != null, "Starting-street selection should be visible.");
        GameObject.Find(mode).GetComponent<Button>().onClick.Invoke();
        for (int players = 2; players <= 10; players++)
            Assert.That(GameObject.Find($"Players {players}"), Is.Not.Null);
        GameObject.Find($"Players {count}").GetComponent<Button>().onClick.Invoke();
        GameObject.Find("Play Selected Mode").GetComponent<Button>().onClick.Invoke();

        yield return WaitFor(() => SceneManager.GetActiveScene().name == "WooJinScene", "The table scene should open.");
        game = GameObject.FindWithTag("GameManager").GetComponent("GameManager");
        SetDealAnimation(false);
        yield return WaitFor(() => Pot() > 0 && Players().Length == count && !IsDealing(),
            "The selected table should deal its first hand.");
    }

    [Test]
    public void PreflopChartsUseSeatRelativeToButtonEvenAfterAFold()
    {
        var players = AddSeats(9);
        SetField(game, "buttonIndex", 0);
        foreach (var player in players) SetField(player, "playerChip", 2000000);
        start.onClick.Invoke();

        var position = game.GetType().GetMethod("PreflopChartPosition", BindingFlags.Instance | BindingFlags.NonPublic);
        var expected = new[] { 0, -1, -1, 6, 5, 4, 3, 2, 1 };
        Assert.That(players.Select(player => position.Invoke(game, new object[] { player })), Is.EqualTo(expected));

        var charts = game.GetType().Assembly.GetType("PreflopCharts");
        var lookup = charts.GetMethod("HandAt", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(lookup.Invoke(null, new[] { (object)3, MakeCard(0, 14), MakeCard(0, 5) }), Is.Not.EqualTo('.'));
        Assert.That(lookup.Invoke(null, new[] { (object)3, MakeCard(0, 14), MakeCard(1, 5) }), Is.EqualTo('.'));

        Invoke(players[3], "Fold");
        Assert.That(position.Invoke(game, new object[] { players[6] }), Is.EqualTo(3));

        var spot = game.GetType().GetMethod("TryGetChartSpot", BindingFlags.Instance | BindingFlags.NonPublic);
        var args = new object[] { players[4], null, 0 };
        Assert.That(spot.Invoke(game, args), Is.True);
        Invoke(players[4], "Raise", 60000);
        Invoke(players[5], "Raise", 180000);
        Assert.That(spot.Invoke(game, args), Is.True);
        Assert.That(args[1], Is.EqualTo(players[5]));
        Assert.That(args[2], Is.EqualTo(60000));
    }

    [Test]
    public void CumulativeShortAllInsReopenOnlyAfterFullIncrement()
    {
        var players = AddSeats(5);
        SetField(game, "buttonIndex", 4);
        SetField(players[3], "playerChip", 75000);
        SetField(players[4], "playerChip", 100000);
        start.onClick.Invoke();

        Invoke(players[2], "Raise", 60000);
        Invoke(players[3], "Allin");
        Assert.That(Invoke(game, "CanIncreaseBet", players[2]), Is.False);
        Invoke(players[4], "Allin");
        Assert.That(Invoke(game, "CanIncreaseBet", players[2]), Is.True);
        Assert.That(game.GetType().GetProperty("MinimumRaiseTo").GetValue(game), Is.EqualTo(140000));

        Invoke(players[0], "Call");
        Invoke(players[1], "Fold");
        Assert.That(Field<bool>(players[2], "isMyTurn"), Is.True);
        Assert.That(Invoke(game, "CanIncreaseBet", players[2]), Is.True);
    }

    [Test]
    public void HeadsUpTransitionDoesNotRepeatThePreviousBigBlind()
    {
        var players = AddSeats(3);
        SetField(players[0], "playerChip", 0);
        SetField(game, "buttonIndex", 0);
        SetField(game, "bbIndex", 2);
        game.GetType().GetMethod("AdvanceButtonToNextPlayer", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(game, null);
        start.onClick.Invoke();

        Assert.That(Field<int>(game, "buttonIndex"), Is.EqualTo(2));
        Assert.That(Field<int>(game, "sbIndex"), Is.EqualTo(2));
        Assert.That(Field<int>(game, "bbIndex"), Is.EqualTo(1));
        Assert.That(Field<bool>(players[2], "isMyTurn"), Is.True);
    }

    [Test]
    public void ThreeWayTiePaysOddChipsClockwiseOnePerWinner()
    {
        var players = AddSeats(5);
        for (int i = 0; i < players.Length; i++)
        {
            SetField(players[i], "playerChip", 0);
            SetField(players[i], "contributedThisHand", i < 3 ? 100 : 1);
            SetField(players[i], "canPlay", i < 3);
            AddHoleCards(players[i], MakeCard(1, 2 + i), MakeCard(2, 2 + i));
        }

        Settle(players, new[] { players[2], players[0], players[1], players[3], players[4] },
            MakeCard(0, 10), MakeCard(0, 11), MakeCard(0, 12), MakeCard(0, 13), MakeCard(0, 14));

        Assert.That(players.Select(Stack), Is.EqualTo(new[] { 101, 100, 101, 0, 0 }));
    }

    [Test]
    public void DifferentMainAndSidePotWinnersAndRefundConserveChips()
    {
        var players = AddSeats(3);
        for (int i = 0; i < players.Length; i++)
        {
            SetField(players[i], "playerChip", 0);
            AddHoleCards(players[i], MakeCard(0, 14 - i), MakeCard(1, 14 - i));
        }
        SetField(players[0], "contributedThisHand", 100);
        SetField(players[1], "contributedThisHand", 300);
        SetField(players[2], "contributedThisHand", 350);

        string result = Settle(players, players, MakeCard(2, 2), MakeCard(3, 4), MakeCard(1, 7),
            MakeCard(0, 9), MakeCard(2, 11));

        Assert.That(players.Select(Stack), Is.EqualTo(new[] { 300, 400, 50 }));
        Assert.That(result, Does.Contain("Main pot").And.Contain("Side pot").And.Contain("Uncalled"));
    }

    [Test]
    public void BatchRunsTwoThousandHandsAndReplaysRecordedActions()
    {
        var players = AddSeats(5);
        SetField(players[1], "playerChip", 85000);
        var before = players.Select(Stack).ToArray();
        var hands = (Array)Invoke(game, "SimulateHands", 2000, 741029, false);
        Assert.That(hands.Length, Is.EqualTo(2000));
        foreach (object hand in hands)
        {
            var board = (string[])hand.GetType().GetField("board").GetValue(hand);
            Assert.That(board.Distinct().Count(), Is.EqualTo(board.Length));
        }

        var repeated = (Array)Invoke(game, "SimulateHands", 1, 741029, false);
        Assert.That(JsonUtility.ToJson(repeated.GetValue(0)), Is.EqualTo(JsonUtility.ToJson(hands.GetValue(0))));
        string saved = JsonUtility.ToJson(hands.GetValue(0));
        Assert.That(JsonUtility.ToJson(Invoke(game, "ReplayHandJson", saved)), Is.EqualTo(saved));
        for (int i = 0; i < hands.Length; i += 97)
            Assert.That(JsonUtility.ToJson(Invoke(game, "ReplayHand", hands.GetValue(i))),
                Is.EqualTo(JsonUtility.ToJson(hands.GetValue(i))));
        Assert.That(players.Select(Stack), Is.EqualTo(before));
        Assert.That(Pot(), Is.Zero);
    }

    [Test]
    public void AiRangeAndBaselineCanBeComparedOnPairedDeals()
    {
        RunAiRangeBenchmark(24);
    }

    [Test]
    [Category("Benchmark")]
    public void AiRangeBenchmarkRunsFourThousandHands()
    {
        RunAiRangeBenchmark(2000);
    }

    private void RunAiRangeBenchmark(int pairCount)
    {
        var players = AddSeats(2);
        SetField(players[0], "playerChip", 3000000);
        SetField(players[1], "playerChip", 2500000);
        int[] initialStacks = players.Select(Stack).ToArray();
        var botType = game.GetType().Assembly.GetType("AIPlayer");
        var first = players[0].gameObject.AddComponent(botType);
        var second = players[1].gameObject.AddComponent(botType);
        SetField(first, "useActionRanges", false);
        SetField(second, "useActionRanges", true);
        var benchmark = game.GetType().Assembly.GetType("PokerAiBenchmark");
        var result = benchmark.GetMethod("Run").Invoke(null, new object[] { game, pairCount, 14051 });
        var type = result.GetType();
        double mean = (double)type.GetProperty("RangeBbPer100").GetValue(result);
        double lower = (double)type.GetProperty("Lower95").GetValue(result);
        double upper = (double)type.GetProperty("Upper95").GetValue(result);
        Assert.That(type.GetProperty("PairCount").GetValue(result), Is.EqualTo(pairCount));
        Assert.That(type.GetProperty("StartingStackBb").GetValue(result), Is.EqualTo(100d));
        Assert.That(mean, Is.InRange(lower, upper));
        Assert.That(players.Select(Stack), Is.EqualTo(initialStacks));
        Assert.That(Field<bool>(first, "useActionRanges"), Is.False);
        Assert.That(Field<bool>(second, "useActionRanges"), Is.True);
        TestContext.WriteLine(result.ToString());
    }

    private Component[] AddSeats(int count)
    {
        for (int i = 0; i < count; i++) addPlayer.onClick.Invoke();
        var table = GameObject.Find("Table").transform;
        return Enumerable.Range(0, count).Select(i => table.GetChild(i).GetComponentsInChildren<MonoBehaviour>()
            .Single(component => component.GetType().Name == "Player")).ToArray();
    }

    private object MakeCard(int suit, int rank)
    {
        return Activator.CreateInstance(game.GetType().Assembly.GetType("CardData"), suit, rank, null);
    }

    private static void AddHoleCards(Component player, params object[] cards)
    {
        var hole = (IList)player.GetType().GetField("HoleCards", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(player);
        foreach (var card in cards) hole.Add(card);
    }

    private string Settle(Component[] players, Component[] clockwise, params object[] board)
    {
        var assembly = game.GetType().Assembly;
        var sidePot = assembly.GetType("SidePot");
        var playerType = assembly.GetType("Player");
        var playerList = TypedList(playerType, players);
        var pots = sidePot.GetMethod("BuildPots").Invoke(null, new[] { playerList, null, (object)0 });
        return sidePot.GetMethod("DistributeAllPots").Invoke(null,
            new[] { pots, TypedList(assembly.GetType("CardData"), board), TypedList(playerType, clockwise), null }).ToString();
    }

    private static IList TypedList(Type type, IEnumerable items)
    {
        var list = (IList)Activator.CreateInstance(typeof(System.Collections.Generic.List<>).MakeGenericType(type));
        foreach (var item in items) list.Add(item);
        return list;
    }

    private static object Invoke(Component component, string name, params object[] args)
        => component.GetType().GetMethod(name).Invoke(component, args);

    private static void SetField(Component component, string name, object value)
        => component.GetType().GetField(name).SetValue(component, value);

    // Runtime scripts are in Unity's predefined Assembly-CSharp. Inspect scene
    // components by name so these tests do not change the game's assembly layout.
    private static T Field<T>(Component component, string name)
    {
        return (T)component.GetType().GetField(name).GetValue(component);
    }

    private Component[] Players() => Field<IEnumerable>(game, "turnOrder").Cast<Component>().ToArray();
    private int Pot() => Field<int>(game, "pots");
    private static int Stack(Component player) => Field<int>(player, "playerChip");

    private static T CanvasControl<T>(string name) where T : Component
    {
        return GameObject.Find("Canvas").transform.Find(name).GetComponent<T>();
    }

    private static MonoBehaviour[] HoleCards(Component player)
    {
        return player.GetComponentsInChildren<MonoBehaviour>()
            .Where(component => component.GetType().Name == "Card").ToArray();
    }

    private static int BoardCount()
    {
        var table = GameObject.Find("Table").transform;
        string[] boardPositions = { "Plop1", "Plop2", "Plop3", "Turn", "River" };
        return boardPositions.Count(position => table.Find(position).childCount > 0);
    }

    private static IEnumerator WaitFor(Func<bool> condition, string message)
    {
        float timeout = Time.realtimeSinceStartup + 12f;
        while (!condition() && Time.realtimeSinceStartup < timeout)
            yield return null;

        Assert.That(condition(), Is.True, message);
    }
}

