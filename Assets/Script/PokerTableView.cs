using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
public sealed class PokerTableView : MonoBehaviour
{
    [SerializeField] private GameManager game;
    [SerializeField] private Camera tableCamera;
    [SerializeField] private Sprite panelSprite;

    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Color Ink = new Color32(13, 21, 29, 255);
    private static readonly Color Panel = new Color32(23, 35, 45, 255);
    private static readonly Color Line = new Color32(62, 79, 87, 255);
    private static readonly Color Paper = new Color32(237, 243, 242, 255);
    private static readonly Color Muted = new Color32(157, 180, 185, 255);
    private static readonly Color Gold = new Color32(239, 199, 126, 255);
    private static readonly Color Mint = new Color32(146, 225, 187, 255);
    private static readonly Color Rose = new Color32(246, 171, 164, 255);
    private readonly Dictionary<Seat, SeatBadge> seats = new Dictionary<Seat, SeatBadge>();
    private readonly List<ButtonVisual> buttonVisuals = new List<ButtonVisual>();

    private RectTransform canvas;
    private Font font;
    private Text blinds;
    private Text status;
    private Text actionLimits;
    private Text pot;
    private Image potPanel;
    private Text potStreet;
    private Text result;
    private Image resultPanel;
    private Text raiseButtonLabel;
    private RectTransform raisePanel;
    private RectTransform menuButton;
    private Image dealerMarker;
    private Transform tableCenter;
    private RectTransform unitButton;
    private Text unitLabel;
    private Text raiseTitle, raiseMinimum, raiseMaximum;
    private Slider raiseSlider;
    private InputField raiseInput;
    private readonly Button[] presetButtons = new Button[PokerBetSizing.PresetCount];
    private readonly Text[] presetLabels = new Text[PokerBetSizing.PresetCount];
    private Player raisePlayer;
    private Street raiseStreet;
    private int minRaise, maxRaise, raiseAmount;
    private string formattedInput;
    private GameObject[] manualTableButtons;
    private bool practiceControlsShown;

    private void Awake()
    {
        canvas = (RectTransform)transform;
        pot = transform.Find("팟").GetComponent<Text>();
        result = transform.Find("승자표시").GetComponent<Text>();
        font = pot.font != null ? pot.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        tableCamera.backgroundColor = Ink;

        var header = Bar("Table Header", true, 70);
        Label(header, "Title", "TEXAS HOLD'EM", 24, Paper, new Vector2(0, 0.5f),
            new Vector2(146, 10), new Vector2(244, 30), TextAnchor.MiddleLeft, true);
        blinds = Label(header, "Blinds", "", 12, Mint, new Vector2(0, 0.5f),
            new Vector2(146, -15), new Vector2(244, 22), TextAnchor.MiddleLeft);

        var topRight = new Vector2(1, 1);
        StyleButton("초기화", "RESET", topRight, new Vector2(-436, -35), 98, ButtonIcon.Reset, Panel, Muted);
        StyleButton("추가", "PLAYER", topRight, new Vector2(-320, -35), 114, ButtonIcon.Add, Panel, Mint);
        StyleButton("AI추가", "AI", topRight, new Vector2(-212, -35), 82, ButtonIcon.Add, Panel, Mint);
        StyleButton("스타트", "START HAND", topRight, new Vector2(-92, -35), 138, ButtonIcon.Play, Gold, Ink, primary: true);
        manualTableButtons = new[]
        {
            transform.Find("초기화").gameObject, transform.Find("추가").gameObject,
            transform.Find("AI추가").gameObject, transform.Find("스타트").gameObject
        };
        var menuImage = Surface(canvas, "Mode Menu", Panel, topRight, new Vector2(-553, -35), new Vector2(110, 38));
        menuImage.raycastTarget = true;
        menuButton = menuImage.rectTransform;
        Label(menuButton, "Label", "MENU", 13, Paper, Center, Vector2.zero, new Vector2(100, 34), TextAnchor.MiddleCenter, true);
        var menu = menuButton.gameObject.AddComponent<Button>();
        menu.onClick.AddListener(() => SceneManager.LoadScene("StartScene", LoadSceneMode.Single));
        StyleButton("Mode Menu", "MENU", topRight, menuButton.anchoredPosition, 110, ButtonIcon.Back, Panel, Mint);

        var unitImage = Surface(canvas, "Chip Display", Panel, topRight, new Vector2(-670, -35), new Vector2(104, 38));
        unitImage.raycastTarget = true;
        unitButton = unitImage.rectTransform;
        Label(unitButton, "Label", "CHIPS", 13, Paper, Center, Vector2.zero, new Vector2(96, 34), TextAnchor.MiddleCenter, true);
        unitButton.gameObject.AddComponent<Button>().onClick.AddListener(ToggleUnits);
        unitLabel = StyleButton("Chip Display", "CHIPS", topRight, unitButton.anchoredPosition, 104,
            ButtonIcon.Units, Panel, Mint);

        var footer = Bar("Action Bar", false, 68);
        Label(footer, "Action Label", "TABLE ACTION", 12, Muted, new Vector2(0, 0.5f),
            new Vector2(120, 0), new Vector2(192, 24), TextAnchor.MiddleLeft, true);
        status = Label(footer, "Turn Status", "", 14, Paper, new Vector2(1, 0.5f),
            new Vector2(-148, 9), new Vector2(248, 24), TextAnchor.MiddleRight, true);
        actionLimits = Label(footer, "Action Limits", "", 11, Muted, new Vector2(1, 0.5f),
            new Vector2(-148, -12), new Vector2(248, 19), TextAnchor.MiddleRight);

        var bottom = new Vector2(0.5f, 0);
        StyleButton("폴드", "FOLD", bottom, new Vector2(-246, 34), 112, ButtonIcon.Fold, Panel, Muted);
        StyleButton("체크", "CHECK", bottom, new Vector2(-123, 34), 112, ButtonIcon.Check, Panel, Paper);
        StyleButton("콜", "CALL", bottom, new Vector2(0, 34), 112, ButtonIcon.Call, new Color32(24, 73, 60, 255), Mint);
        raiseButtonLabel = StyleButton("레이즈", "RAISE", bottom, new Vector2(123, 34), 120,
            ButtonIcon.Raise, Gold, Ink, primary: true);
        StyleButton("올인", "ALL IN", bottom, new Vector2(246, 34), 112, ButtonIcon.AllIn, new Color32(87, 41, 49, 255), Rose);

        potPanel = Surface(canvas, "Pot Panel", Panel, Center, Vector2.zero, new Vector2(186, 66));
        SetRect(pot.rectTransform, Center, new Vector2(0, -12), new Vector2(166, 35));
        StyleText(pot, 26, Paper, TextAnchor.MiddleCenter, true);
        potStreet = Label(potPanel.rectTransform, "Pot Street", "", 12, Mint, Center,
            new Vector2(0, 16), new Vector2(168, 22), TextAnchor.MiddleCenter, true);
        pot.transform.SetAsLastSibling();

        resultPanel = Surface(canvas, "Result Panel", Panel, Center, Vector2.zero, new Vector2(590, 144));
        Label(resultPanel.rectTransform, "Result Title", "HAND RESULT", 12, Gold, Center,
            new Vector2(0, 56), new Vector2(550, 20), TextAnchor.MiddleCenter, true);
        SetRect(result.rectTransform, Center, Vector2.zero, new Vector2(548, 106));
        StyleText(result, 18, Paper, TextAnchor.MiddleCenter, true);
        result.resizeTextForBestFit = true;
        result.resizeTextMinSize = 9;
        result.resizeTextMaxSize = 18;
        resultPanel.gameObject.SetActive(false);
        result.transform.SetAsLastSibling();

        BuildRaisePanel(bottom);

        dealerMarker = Surface(canvas, "Dealer Marker", Gold, Center, Vector2.zero, new Vector2(24, 24));
        tableCenter = GameObject.Find("Table").transform;
        Label(dealerMarker.rectTransform, "Dealer", "D", 14, Ink, Center, Vector2.zero,
            new Vector2(24, 24), TextAnchor.MiddleCenter, true);
        dealerMarker.gameObject.SetActive(false);
    }

    private void BuildRaisePanel(Vector2 bottom)
    {
        raisePanel = (RectTransform)transform.Find("RaisePanel");
        SetRect(raisePanel, bottom, new Vector2(0, 178), new Vector2(598, 200));
        Surface(raisePanel, "Raise Background", Panel, Center, Vector2.zero, raisePanel.sizeDelta)
            .transform.SetAsFirstSibling();
        raiseTitle = Label(raisePanel, "Raise Title", "RAISE TO", 14, Gold, Center,
            new Vector2(-147, 72), new Vector2(250, 25), TextAnchor.MiddleLeft, true);

        for (int i = 0; i < presetButtons.Length; i++)
        {
            int index = i;
            presetButtons[i] = RaisePanelButton($"Raise Preset {i + 1}", "", new Vector2((i - 1.5f) * 138, 28),
                new Vector2(128, 42), Ink, Paper, () => SelectPreset(index), out presetLabels[i]);
        }

        raiseSlider = raisePanel.Find("RaiseSlider").GetComponent<Slider>();
        var sliderRect = raiseSlider.GetComponent<RectTransform>();
        sliderRect.localRotation = Quaternion.identity;
        SetRect(sliderRect, Center, new Vector2(0, -16), new Vector2(546, 32));
        raiseSlider.direction = Slider.Direction.RightToLeft;
        raiseSlider.transform.Find("Background").GetComponent<Image>().color = Line;
        raiseSlider.fillRect.GetComponent<Image>().color = Gold;
        raiseSlider.minValue = 0;
        raiseSlider.maxValue = 1;
        raiseSlider.wholeNumbers = false;
        raiseSlider.onValueChanged.AddListener(value => SetRaiseAmount(PokerBetSizing.SliderAmount(minRaise, maxRaise, value)));

        raiseMinimum = Label(raisePanel, "Minimum Raise", "", 11, Muted, Center,
            new Vector2(146, -39), new Vector2(250, 18), TextAnchor.MiddleRight);
        raiseMaximum = Label(raisePanel, "Maximum Raise", "", 11, Muted, Center,
            new Vector2(-146, -39), new Vector2(250, 18), TextAnchor.MiddleLeft);

        var raiseValue = raisePanel.Find("RaiseValueText").GetComponent<Text>();
        var inputImage = Surface(raisePanel, "Raise Amount Input", Ink, Center, new Vector2(173, 72), new Vector2(196, 34));
        inputImage.raycastTarget = true;
        raiseInput = inputImage.gameObject.AddComponent<InputField>();
        raiseInput.targetGraphic = inputImage;
        raiseValue.transform.SetParent(inputImage.transform, false);
        SetRect(raiseValue.rectTransform, Center, Vector2.zero, new Vector2(178, 28));
        StyleText(raiseValue, 20, Paper, TextAnchor.MiddleRight, true);
        raiseInput.textComponent = raiseValue;
        raiseInput.onEndEdit.AddListener(value => CommitRaiseInput(value));

        RaisePanelButton("Cancel Raise", "CANCEL", new Vector2(-74, -72), new Vector2(128, 33), Ink, Paper,
            CloseRaisePanel, out _);
        RaisePanelButton("Confirm Raise", "CONFIRM", new Vector2(74, -72), new Vector2(128, 33), Gold, Ink,
            ConfirmRaise, out _);
        raisePanel.gameObject.SetActive(false);
    }

    private Button RaisePanelButton(string name, string label, Vector2 position, Vector2 size, Color background,
        Color foreground, System.Action action, out Text text)
    {
        var image = Surface(raisePanel, name, background, Center, position, size);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        text = Label(image.rectTransform, "Label", label, 13, foreground, Center, Vector2.zero,
            size - new Vector2(8, 2), TextAnchor.MiddleCenter, true);
        return button;
    }

    internal void ToggleRaisePanel(Player player)
    {
        if (player == raisePlayer && RaiseStillLegal())
        {
            ConfirmRaise();
            return;
        }
        if (game.IsDealing || !player.isMyTurn || !game.CanIncreaseBet(player)) return;

        minRaise = game.MinimumRaiseTo;
        maxRaise = player.contributedThisRound + player.playerChip;
        if (maxRaise < minRaise) return;

        raisePlayer = player;
        raiseStreet = game.currentStreet;
        raisePanel.gameObject.SetActive(true);
        raiseSlider.interactable = minRaise < maxRaise;
        SetRaiseAmount(minRaise);
        RefreshRaiseLabels();
    }

    private bool RaiseStillLegal()
        => raisePlayer != null && raisePlayer.isMyTurn && !game.IsDealing && game.currentStreet == raiseStreet
            && game.CanIncreaseBet(raisePlayer);

    private (string label, int total) Preset(int index)
        => PokerBetSizing.Preset(index, raiseStreet == Street.Preflop, game.bigBlind, game.pots,
            game.GetCallCost(raisePlayer), game.beforeBettingChip);

    private void SelectPreset(int index)
    {
        if (!RaiseStillLegal()) return;
        int total = Preset(index).total;
        if (total >= minRaise && total <= maxRaise) SetRaiseAmount(total);
    }

    private void SetRaiseAmount(int total)
    {
        raiseAmount = Mathf.Clamp(total, minRaise, maxRaise);
        raiseSlider.SetValueWithoutNotify(PokerBetSizing.SliderPosition(minRaise, maxRaise, raiseAmount));
        formattedInput = PokerBetSizing.Format(raiseAmount, game.bigBlind, game.ShowBigBlinds, input: true);
        raiseInput.SetTextWithoutNotify(formattedInput);
    }

    private void CommitRaiseInput(string value)
    {
        if (raisePlayer == null || value == formattedInput) return;
        SetRaiseAmount(PokerBetSizing.TryRead(value, game.bigBlind, game.ShowBigBlinds, minRaise, maxRaise, out int total)
            ? total : raiseAmount);
    }

    private void ConfirmRaise()
    {
        if (!RaiseStillLegal()) { CloseRaisePanel(); return; }
        CommitRaiseInput(raiseInput.text);
        Player player = raisePlayer;
        CloseRaisePanel();
        player.Raise(raiseAmount);
    }

    private void CloseRaisePanel()
    {
        raisePlayer = null;
        raisePanel.gameObject.SetActive(false);
    }

    private void ToggleUnits()
    {
        if (RaiseStillLegal()) CommitRaiseInput(raiseInput.text);
        game.ToggleChipDisplay();
        unitLabel.text = game.ShowBigBlinds ? "BB" : "CHIPS";
        if (!RaiseStillLegal()) return;
        SetRaiseAmount(raiseAmount);
        RefreshRaiseLabels();
    }

    private void RefreshRaiseLabels()
    {
        raiseTitle.text = game.ShowBigBlinds ? "RAISE TO  /  BB" : "RAISE TO  /  CHIPS";
        raiseMinimum.text = "MIN  " + game.FormatChips(minRaise);
        raiseMaximum.text = "MAX  " + game.FormatChips(maxRaise);
        for (int i = 0; i < presetButtons.Length; i++)
        {
            var preset = Preset(i);
            bool legal = preset.total >= minRaise && preset.total <= maxRaise;
            presetButtons[i].interactable = legal;
            presetLabels[i].color = legal ? Paper : Muted;
            presetLabels[i].text = preset.label + "\n" + game.FormatChips(preset.total);
        }
    }

    private void LateUpdate()
    {
        tableCamera.orthographicSize = Mathf.Max(5.75f, 9.4f / tableCamera.aspect);
        if (game.IsPracticeSession && !practiceControlsShown)
        {
            practiceControlsShown = true;
            foreach (var button in manualTableButtons) button.SetActive(false);
            menuButton.anchoredPosition = new Vector2(-81, -35);
            unitButton.anchoredPosition = new Vector2(-199, -35);
        }

        if (game.IsPracticeSession)
        {
            string mode = game.StartMode == HandStartMode.Flop ? "FLOP START" : "PREFLOP START";
            blinds.text = $"{mode}  /  {game.FormatChips(game.smallBlind)}  ·  {game.FormatChips(game.bigBlind)}";
        }
        else
            blinds.text = $"NO LIMIT   /   {game.FormatChips(game.smallBlind)}  ·  {game.FormatChips(game.bigBlind)}";

        bool showingResult = result.gameObject.activeSelf;
        pot.enabled = !showingResult;
        potPanel.gameObject.SetActive(!showingResult);
        potPanel.rectTransform.anchoredPosition = Project(new Vector3(0, 1.55f));
        pot.rectTransform.anchoredPosition = potPanel.rectTransform.anchoredPosition + new Vector2(0, -12);
        potStreet.text = game.CanStartHand
            ? "TABLE POT" : $"{game.currentStreet.ToString().ToUpperInvariant()}  /  POT";

        resultPanel.gameObject.SetActive(showingResult);
        if (showingResult)
        {
            resultPanel.rectTransform.anchoredPosition = Project(new Vector3(0, 0.63f)) + new Vector2(0, 82);
            result.rectTransform.anchoredPosition = resultPanel.rectTransform.anchoredPosition + new Vector2(0, -10);
        }

        if (raisePanel.gameObject.activeSelf && !RaiseStillLegal()) CloseRaisePanel();
        raiseButtonLabel.text = raisePanel.gameObject.activeSelf ? "CONFIRM" : "RAISE";
        foreach (var visual in buttonVisuals)
            visual.Refresh();

        status.text = game.IsDealing ? "DEALING" : (game.CanStartHand ? "WAITING FOR PLAYERS" : "NEXT HAND");
        actionLimits.text = "";
        Seat dealerSeat = null;
        for (int i = 0; i < game.seatOrder.Count; i++)
        {
            Seat seat = game.seatOrder[i];
            if (seat == null) continue;
            if (!seats.TryGetValue(seat, out SeatBadge badge))
            {
                badge = CreateSeatBadge(i + 1);
                seats.Add(seat, badge);
            }

            Vector3 position = seat.transform.position;
            position.x += 0.45f; // Center the label under the pair of hole cards.
            position.y += position.y >= 0 ? 1.12f : -1.12f;
            badge.Root.rectTransform.anchoredPosition = Project(position);

            var player = seat.GetComponentInChildren<Player>();
            bool inHand = !game.CanStartHand && game.turnOrder.Contains(player);
            if (inHand && i == game.buttonIndex) dealerSeat = seat;
            bool acting = !game.IsDealing && player != null && player.isMyTurn;
            badge.Root.color = acting ? Gold : (player == null ? Line : new Color32(99, 124, 122, 255));
            badge.Stack.text = player == null ? "OPEN SEAT" : game.FormatChips(player.playerChip);
            badge.Stack.color = player == null ? Muted : Paper;
            string positionLabel = inHand && player != null ? SeatPosition(i) : "";
            string role = player == null ? "" : (player.GetComponent<AIPlayer>() != null ? "AI" : "YOU");
            badge.Role.text = positionLabel.Length == 0 ? role : $"{role}  {positionLabel}";
            badge.Role.color = positionLabel.Length == 0 ? Muted : Gold;
            badge.State.text = acting ? "TURN" : (inHand && player != null ? SeatState(player) : "");
            badge.State.color = acting ? Gold : Mint;
            if (acting)
            {
                status.text = $"{badge.Name.text} TO ACT";
                int call = Mathf.Min(player.playerChip, game.GetCallCost(player));
                string minimum = player.contributedThisRound + player.playerChip >= game.MinimumRaiseTo
                    ? $"  /  MIN RAISE {game.FormatChips(game.MinimumRaiseTo)}" : "  /  ALL-IN ONLY";
                actionLimits.text = $"TO CALL {game.FormatChips(call)}" + (game.CanIncreaseBet(player) ? minimum : "");
            }
        }

        dealerMarker.gameObject.SetActive(dealerSeat != null);
        if (dealerSeat != null)
        {
            Vector3 holeCardCenter = dealerSeat.transform.position + Vector3.right * 0.45f;
            dealerMarker.rectTransform.anchoredPosition = Project(Vector3.Lerp(holeCardCenter, tableCenter.position, 0.32f));
        }
    }

    private static string SeatState(Player player)
    {
        if (!player.canPlay) return "FOLD";
        if (player.isAllIn) return "ALL IN";
        return "";
    }

    private string SeatPosition(int seatIndex)
    {
        if (seatIndex == game.sbIndex) return "SB";
        if (seatIndex == game.bbIndex) return "BB";
        return "";
    }

    private Vector2 Project(Vector3 world)
    {
        Vector3 point = tableCamera.WorldToViewportPoint(world);
        return new Vector2((point.x - 0.5f) * canvas.rect.width, (point.y - 0.5f) * canvas.rect.height);
    }

    private SeatBadge CreateSeatBadge(int number)
    {
        var root = Surface(canvas, $"Seat Badge {number:00}", Line, Center, Vector2.zero, new Vector2(132, 48));
        root.transform.SetAsFirstSibling();
        var face = Surface(root.rectTransform, "Face", Ink, Center, Vector2.zero, new Vector2(130, 46));
        var badge = new SeatBadge
        {
            Root = root,
            Name = Label(face.rectTransform, "Seat", $"SEAT {number:00}", 10, Muted, Center,
                new Vector2(-31, 12), new Vector2(52, 16), TextAnchor.MiddleLeft, true),
            Stack = Label(face.rectTransform, "Stack", "", 16, Paper, Center,
                new Vector2(-20, -8), new Vector2(78, 24), TextAnchor.MiddleLeft, true),
            Role = Label(face.rectTransform, "Role", "", 9, Muted, Center,
                new Vector2(29, 12), new Vector2(64, 16), TextAnchor.MiddleRight, true),
            State = Label(face.rectTransform, "State", "", 9, Mint, Center,
                new Vector2(37, -8), new Vector2(44, 18), TextAnchor.MiddleRight, true)
        };
        badge.Stack.resizeTextForBestFit = true;
        badge.Stack.resizeTextMinSize = 11;
        badge.Stack.resizeTextMaxSize = 16;
        return badge;
    }

    private RectTransform Bar(string name, bool top, float height)
    {
        var background = Surface(canvas, name, Ink, Center, Vector2.zero, Vector2.zero);
        background.sprite = null;
        background.type = Image.Type.Simple;
        var rect = background.rectTransform;
        float edge = top ? 1 : 0;
        rect.anchorMin = new Vector2(0, edge);
        rect.anchorMax = new Vector2(1, edge);
        rect.anchoredPosition = new Vector2(0, top ? -height / 2 : height / 2);
        rect.sizeDelta = new Vector2(0, height);
        rect.SetAsFirstSibling();
        return rect;
    }

    private Text StyleButton(string objectName, string label, Vector2 anchor, Vector2 offset, float width,
        ButtonIcon icon, Color fill, Color accent, bool primary = false)
    {
        var button = transform.Find(objectName).GetComponent<Button>();
        var rect = button.GetComponent<RectTransform>();
        float height = anchor.y == 0 ? 48 : 38;
        SetRect(rect, anchor, offset, new Vector2(width, height));

        var outline = button.GetComponent<Image>();
        outline.sprite = panelSprite;
        outline.type = Image.Type.Sliced;
        var shadow = button.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(8, 15, 20, 255);
        shadow.effectDistance = new Vector2(0, -2);

        var face = Surface(rect, "Button Face", Color.white, Center, Vector2.zero, new Vector2(width - 2, height - 2));
        face.transform.SetAsFirstSibling();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.ColorTint;

        var colors = button.colors;
        colors.normalColor = fill;
        colors.highlightedColor = Color.Lerp(fill, Paper, 0.18f);
        colors.selectedColor = Color.Lerp(fill, Paper, 0.26f);
        colors.pressedColor = Color.Lerp(fill, Ink, 0.19f);
        colors.disabledColor = Color.Lerp(Ink, Panel, 0.48f);
        colors.colorMultiplier = 1;
        colors.fadeDuration = 0.10f;
        button.colors = colors;

        var well = Surface(rect, "Action Icon", primary ? Color.Lerp(Gold, Ink, 0.18f) : Ink,
            new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(26, 26));
        DrawButtonIcon(well.rectTransform, icon, accent);

        var text = button.GetComponentInChildren<Text>();
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(40, 0);
        text.rectTransform.offsetMax = new Vector2(-6, 0);
        text.resizeTextForBestFit = false;
        text.text = label;
        StyleText(text, anchor.y == 0 ? 14 : 13, primary ? Ink : Paper, TextAnchor.MiddleLeft, true);

        var visual = new ButtonVisual
        {
            Button = button,
            Outline = outline,
            Label = text,
            Glyph = well.gameObject.AddComponent<CanvasGroup>(),
            OutlineColor = primary ? Color.Lerp(Gold, Paper, 0.35f) : Color.Lerp(Line, accent, 0.28f),
            LabelColor = text.color
        };
        visual.Refresh();
        buttonVisuals.Add(visual);
        return text;
    }

    private void DrawButtonIcon(RectTransform icon, ButtonIcon type, Color color)
    {
        void Stroke(float x1, float y1, float x2, float y2)
        {
            var from = new Vector2(x1, y1);
            var to = new Vector2(x2, y2);
            Vector2 delta = to - from;
            var line = Surface(icon, "Stroke", color, Center, (from + to) / 2, new Vector2(delta.magnitude + 1, 1.8f));
            line.sprite = null;
            line.type = Image.Type.Simple;
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        switch (type)
        {
            case ButtonIcon.Reset:
                Stroke(5, 2, 3, 6);
                Stroke(3, 6, -3, 6);
                Stroke(-3, 6, -6, 2);
                Stroke(-6, 2, -6, -3);
                Stroke(-6, -3, -2, -6);
                Stroke(-2, -6, 3, -6);
                Stroke(5, 2, 5, 7);
                Stroke(5, 2, 0, 2);
                break;
            case ButtonIcon.Add:
                Stroke(-5, 0, 5, 0);
                Stroke(0, -5, 0, 5);
                break;
            case ButtonIcon.Play:
                Stroke(-3, -6, -3, 6);
                Stroke(-3, 6, 6, 0);
                Stroke(6, 0, -3, -6);
                break;
            case ButtonIcon.Fold:
                Stroke(-5, 5, 5, -5);
                Stroke(-5, -5, 5, 5);
                break;
            case ButtonIcon.Check:
                Stroke(-6, -1, -2, -5);
                Stroke(-2, -5, 6, 4);
                break;
            case ButtonIcon.Call:
                Stroke(-5, 3, 5, 3);
                Stroke(-5, -3, 5, -3);
                break;
            case ButtonIcon.Raise:
                Stroke(-5, 0, 0, 5);
                Stroke(0, 5, 5, 0);
                Stroke(0, 5, 0, -6);
                break;
            case ButtonIcon.AllIn:
                Stroke(-5, 2, 0, 7);
                Stroke(0, 7, 5, 2);
                Stroke(-5, -4, 0, 1);
                Stroke(0, 1, 5, -4);
                break;
            case ButtonIcon.Back:
                Stroke(-6, 0, 6, 0);
                Stroke(-6, 0, 0, 5);
                Stroke(-6, 0, 0, -5);
                break;
            case ButtonIcon.Units:
                Stroke(-6, 3, 6, 3);
                Stroke(6, 3, 3, 6);
                Stroke(-6, -3, 6, -3);
                Stroke(-6, -3, -3, -6);
                break;
        }
    }

    private Image Surface(RectTransform parent, string name, Color color, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = panelSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        SetRect(image.rectTransform, anchor, offset, size);
        return image;
    }

    private Text Label(RectTransform parent, string name, string value, int size, Color color, Vector2 anchor,
        Vector2 offset, Vector2 dimensions, TextAnchor alignment, bool bold = false)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        SetRect(text.rectTransform, anchor, offset, dimensions);
        StyleText(text, size, color, alignment, bold);
        text.text = value;
        return text;
    }

    private void StyleText(Text text, int size, Color color, TextAnchor alignment, bool bold)
    {
        text.font = font;
        text.fontSize = size;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Center;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
    }

    private sealed class SeatBadge
    {
        public Image Root;
        public Text Name;
        public Text Stack;
        public Text Role;
        public Text State;
    }

    private enum ButtonIcon { Reset, Add, Play, Fold, Check, Call, Raise, AllIn, Back, Units }

    private sealed class ButtonVisual
    {
        public Button Button;
        public Image Outline;
        public Text Label;
        public CanvasGroup Glyph;
        public Color OutlineColor;
        public Color LabelColor;

        public void Refresh()
        {
            bool enabled = Button.IsInteractable();
            Outline.color = enabled ? OutlineColor : Panel;
            Label.color = enabled ? LabelColor : Muted;
            Glyph.alpha = enabled ? 1 : 0.42f;
        }
    }
}

