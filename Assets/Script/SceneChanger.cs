using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SceneChanger : MonoBehaviour
{
    [SerializeField] private Sprite panelSprite;
    [SerializeField] private AudioClip menuClick;

    private const string TableScene = "WooJinScene";
    private static readonly Color Ink = new Color32(13, 21, 29, 255);
    private static readonly Color Panel = new Color32(23, 35, 45, 255);
    private static readonly Color Line = new Color32(62, 79, 87, 255);
    private static readonly Color Paper = new Color32(237, 243, 242, 255);
    private static readonly Color Muted = new Color32(157, 180, 185, 255);
    private static readonly Color Gold = new Color32(239, 199, 126, 255);
    private static readonly Color Mint = new Color32(146, 225, 187, 255);
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

    private RectTransform modePage;
    private RectTransform seatPage;
    private Button preflopButton;
    private Button flopButton;
    private Button[] seatButtons;
    private Text[] seatLabels;
    private Text seatSummary;
    private CanvasGroup menuInput;
    private Font font;
    private AudioSource menuAudio;
    private HandStartMode mode;
    private int playerCount = PokerTableSetup.MinimumPlayers;
    private bool loading;

    private void Awake()
    {
        menuAudio = gameObject.AddComponent<AudioSource>();
        menuAudio.playOnAwake = false;
        var canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var background = PanelImage(canvas.transform, "Menu Background", Ink, 0, 0, 0, 0);
        background.sprite = null;
        background.type = Image.Type.Simple;
        var backdrop = background.rectTransform;
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

        var outline = PanelImage(canvas.transform, "Setup Outline", Line, 0, 0, 962, 602);
        var frame = PanelImage(outline.transform, "Practice Setup", Panel, 0, 0, 960, 600).rectTransform;
        menuInput = frame.gameObject.AddComponent<CanvasGroup>();
        Label(frame, "Eyebrow", "NO LIMIT   /   PRACTICE TABLE", Mint, 15, -405, 241, 810, 25, true);
        Label(frame, "Title", "TEXAS HOLD'EM", Paper, 43, -405, 201, 810, 55, true);
        PanelImage(frame, "Divider", Line, 0, 163, 810, 1);

        BuildModePage(frame);
        BuildSeatPage(frame);
        seatPage.gameObject.SetActive(false);
    }

    private void Start() => ShowModePage();

    private void BuildModePage(RectTransform frame)
    {
        modePage = Place(frame, "Starting Street", 0, 0, 960, 600);
        Label(modePage, "Step", "01 / 02    CHOOSE A STARTING STREET", Gold, 15, -405, 122, 810, 24, true);

        preflopButton = ModeCard(modePage, "Preflop Mode", "PREFLOP", "Play the full hand",
            "Post blinds and act before any board cards are dealt.", -207, HandStartMode.Preflop);
        flopButton = ModeCard(modePage, "Flop Mode", "FLOP", "Start with three board cards",
            "Each seat posts 1 BB into the pot before flop action.", 207, HandStartMode.Flop);

        Label(modePage, "Session Rules", "100 BB PER HAND   /   2–10 PLAYERS   /   ONE HUMAN SEAT", Muted,
            14, -405, -204, 810, 30, true);
    }

    private Button ModeCard(RectTransform parent, string name, string title, string subtitle, string description,
        float x, HandStartMode startMode)
    {
        var button = MakeButton(parent, name, x, -24, 390, 176, Ink, () => ShowSeatPage(startMode));
        var face = button.GetComponent<RectTransform>();
        Label(face, "Mode", title, Gold, 34, -164, 45, 328, 43, true);
        Label(face, "Subtitle", subtitle, Paper, 18, -164, 4, 328, 25, true);
        Label(face, "Description", description, Muted, 15, -164, -42, 328, 54);
        return button;
    }

    private void BuildSeatPage(RectTransform frame)
    {
        seatPage = Place(frame, "Table Size", 0, 0, 960, 600);
        Label(seatPage, "Step", "02 / 02    CHOOSE A TABLE SIZE", Gold, 15, -405, 122, 810, 24, true);

        int choices = PokerTableSetup.MaximumPlayers - PokerTableSetup.MinimumPlayers + 1;
        seatButtons = new Button[choices];
        seatLabels = new Text[choices];
        for (int i = 0; i < choices; i++)
        {
            int count = i + PokerTableSetup.MinimumPlayers;
            float x = (i % 3 - 1) * 270;
            float y = 63 - i / 3 * 56;
            var button = MakeButton(seatPage, $"Players {count}", x, y, 254, 46, Ink, () => SelectPlayerCount(count));
            seatButtons[i] = button;
            seatLabels[i] = CenteredLabel(button.transform, count == 2 ? "HEADS-UP" : $"{count}-WAY", Paper, 16, 242, 42);
        }

        seatSummary = Label(seatPage, "Table Summary", "", Mint, 16, -397, -126, 794, 36, true);
        Label(seatPage, "Stack Rules", "Stacks reset to 100 BB between hands.", Muted,
            14, -397, -159, 794, 26);

        var back = MakeButton(seatPage, "Back to Mode", -337, -226, 120, 48, Ink, ShowModePage);
        CenteredLabel(back.transform, "BACK", Paper, 15, 112, 44);
        var play = MakeButton(seatPage, "Play Selected Mode", 287, -226, 220, 48, Gold, StartGame);
        CenteredLabel(play.transform, "PLAY HAND", Ink, 17, 212, 44);
    }

    private void ShowModePage()
    {
        seatPage.gameObject.SetActive(false);
        modePage.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject((mode == HandStartMode.Flop ? flopButton : preflopButton).gameObject);
    }

    private void ShowSeatPage(HandStartMode selection)
    {
        mode = selection;
        modePage.gameObject.SetActive(false);
        seatPage.gameObject.SetActive(true);
        SelectPlayerCount(playerCount);
        EventSystem.current?.SetSelectedGameObject(seatButtons[playerCount - PokerTableSetup.MinimumPlayers].gameObject);
    }

    private void SelectPlayerCount(int count)
    {
        playerCount = count;
        for (int i = 0; i < seatButtons.Length; i++)
        {
            bool selected = i + PokerTableSetup.MinimumPlayers == count;
            seatButtons[i].image.color = selected ? Gold : Ink;
            seatLabels[i].color = selected ? Ink : Paper;
        }

        string start = mode == HandStartMode.Flop ? "FLOP START" : "PREFLOP START";
        string opponents = count == 2 ? "1 AI OPPONENT" : $"{count - 1} AI OPPONENTS";
        seatSummary.text = $"{start}    /    YOU + {opponents}    /    100 BB";
    }

    public void StartGame()
    {
        if (loading || !seatPage.gameObject.activeSelf) return;
        if (!Application.CanStreamedLevelBeLoaded(TableScene))
        {
            seatSummary.text = "The table scene could not be loaded.";
            return;
        }

        loading = true;
        menuInput.interactable = false;
        seatSummary.text = "Opening the table...";
        StartCoroutine(OpenTable());
    }

    private IEnumerator OpenTable()
    {
        if (menuClick != null)
            yield return new WaitForSecondsRealtime(menuClick.length);

        PokerSession.Queue(new PokerTableSetup(mode, playerCount));
        SceneManager.LoadSceneAsync(TableScene, LoadSceneMode.Single);
    }

    private Button MakeButton(Transform parent, string name, float x, float y, float w, float h, Color fill, Action action)
    {
        var outline = PanelImage(parent, name, Line, x, y, w, h);
        outline.raycastTarget = true;
        var face = PanelImage(outline.transform, "Button Face", fill, 0, 0, w - 2, h - 2);
        var button = outline.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        var colors = button.colors;
        colors.highlightedColor = new Color32(223, 237, 231, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(187, 205, 195, 255);
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            if (loading) return;
            if (menuClick != null) menuAudio.PlayOneShot(menuClick, 0.65f);
            action();
        });
        return button;
    }

    private Image PanelImage(Transform parent, string name, Color fill, float x, float y, float w, float h)
    {
        var image = Place(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = panelSprite;
        image.type = panelSprite == null ? Image.Type.Simple : Image.Type.Sliced;
        image.color = fill;
        image.raycastTarget = false;
        return image;
    }

    private Text CenteredLabel(Transform parent, string value, Color color, int size, float w, float h)
    {
        var text = Label(parent, "Label", value, color, size, -w / 2, 0, w, h, true);
        text.alignment = TextAnchor.MiddleCenter;
        return text;
    }

    private Text Label(Transform parent, string name, string value, Color color, int size,
        float left, float y, float w, float h, bool bold = false)
    {
        var text = Place(parent, name, left + w / 2, y, w, h).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.color = color;
        text.fontSize = size;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Center;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
}
