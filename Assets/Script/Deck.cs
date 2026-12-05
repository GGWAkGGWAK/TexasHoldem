using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Deck : MonoBehaviour
{
    public List<Seat> seats = new List<Seat>();
    public List<Card> deck = new List<Card>();

    [SerializeField] private List<Card> originalDeck = new List<Card>();
    [SerializeField] private List<Transform> boardCardsPositions = new List<Transform>();
    [SerializeField] private bool animateDealing = true;

    private readonly List<Card> visibleCards = new List<Card>();
    private readonly List<CardData> board = new List<CardData>(5);
    private readonly System.Random previewRandom = new System.Random();
    private readonly Queue<(Card card, Vector3 destination, Player owner)> dealQueue
        = new Queue<(Card, Vector3, Player)>();
    private readonly HashSet<Card> movingCards = new HashSet<Card>();
    private Coroutine dealAnimation;
    private PokerTableAudio tableAudio;
    private Player viewer;
    private bool showdown;
    private bool renderCards;
    internal bool IsDealing => dealAnimation != null;

    private void Awake()
    {
        if (boardCardsPositions.Count == 5) return;

        var table = GameObject.Find("Table").transform;
        boardCardsPositions.Clear();
        for (int i = 10; i < 15; i++)
            boardCardsPositions.Add(table.GetChild(i));
    }

    private void Start() => ShuffleDeck();

    public void InitializeDeck()
    {
        deck.Clear();
        deck.AddRange(originalDeck);
    }

    public void ShuffleDeck()
    {
        var game = FindObjectOfType<GameManager>();
        if (game != null && !game.CanStartHand) return;

        PrepareForHand(previewRandom.Next());
    }

    internal bool CanDealHand(int playerCount, out string error)
    {
        const int boardAndBurnCards = 8;
        if (originalDeck.Count != 52 || playerCount * 2 + boardAndBurnCards > originalDeck.Count)
        {
            error = $"Deck has {originalDeck.Count} cards. Expected a 52-card deck for {playerCount} players.";
            return false;
        }

        var identities = new HashSet<int>();
        for (int i = 0; i < originalDeck.Count; i++)
        {
            var card = originalDeck[i];
            if (card == null)
            {
                error = $"Missing card prefab at deck index {i}.";
                return false;
            }

            var data = card.cardData;
            if (data.cardShape < 0 || data.cardShape > 3 || data.cardNumber < 2 || data.cardNumber > 14)
            {
                error = $"Invalid card {card.name} at deck index {i}: suit {data.cardShape}, rank {data.cardNumber}.";
                return false;
            }

            if (!identities.Add(data.cardShape * 13 + data.cardNumber - 2))
            {
                error = $"Duplicate card {card.name} at deck index {i}: suit {data.cardShape}, rank {data.cardNumber}.";
                return false;
            }
        }

        error = null;
        return true;
    }

    internal void PrepareForHand(int seed, bool render = true, PokerTableAudio audio = null)
    {
        if (dealAnimation != null) StopCoroutine(dealAnimation);
        dealAnimation = null;
        dealQueue.Clear();
        movingCards.Clear();
        viewer = null;
        showdown = false;
        tableAudio = audio;
        InitializeDeck();
        board.Clear();
        renderCards = render;
        foreach (var card in visibleCards)
        {
            if (card == null) continue;
            card.gameObject.SetActive(false);
            Destroy(card.gameObject);
        }
        visibleCards.Clear();

        var random = new System.Random(seed);
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            var card = deck[i];
            deck[i] = deck[j];
            deck[j] = card;
        }
    }

    public void PreflopDealInOrder(List<Seat> order)
    {
        for (int round = 0; round < 2; round++)
        {
            foreach (var seat in order)
            {
                var player = seat.GetComponentInChildren<Player>();
                var template = Draw();
                player.HoleCards.Add(template.cardData);
                if (renderCards)
                {
                    var position = seat.transform.position + Vector3.right * (round * 0.9f);
                    Spawn(template, position, player.transform, player);
                }
            }
        }
    }

    internal void UpdateHoleCardVisibility(Player viewer, bool showdown)
    {
        this.viewer = viewer;
        this.showdown = showdown;
        foreach (var card in visibleCards)
        {
            if (card == null || movingCards.Contains(card)) continue;
            var owner = card.GetComponentInParent<Player>();
            if (owner != null)
                card.SetFaceUp(ShouldShowFace(owner));
        }
    }

    public void Plop() => DealBoard(3);
    public void Turn() => DealBoard(1);
    public void River() => DealBoard(1);

    private void DealBoard(int count)
    {
        Draw(); // Burn before each board street.
        for (int i = 0; i < count; i++)
        {
            var template = Draw();
            if (renderCards)
            {
                var slot = boardCardsPositions[board.Count];
                Spawn(template, slot.position, slot, null);
            }
            board.Add(template.cardData);
        }
    }

    private Card Draw()
    {
        var card = deck[0];
        deck.RemoveAt(0);
        return card;
    }

    private void Spawn(Card template, Vector3 position, Transform parent, Player owner)
    {
        Vector3 origin = transform.position;
        origin.z = position.z - 0.1f;
        var card = Instantiate(template, animateDealing ? origin : position, Quaternion.identity);
        card.transform.SetParent(parent, true);
        visibleCards.Add(card);
        card.SetFaceUp(!animateDealing && ShouldShowFace(owner));
        if (!animateDealing) return;

        card.gameObject.SetActive(false);
        movingCards.Add(card);
        dealQueue.Enqueue((card, position, owner));
        if (dealAnimation == null) dealAnimation = StartCoroutine(AnimateDeals());
    }

    private bool ShouldShowFace(Player owner) => owner == null || owner == viewer || (showdown && owner.canPlay);

    private IEnumerator AnimateDeals()
    {
        const float duration = 0.10f;
        while (dealQueue.Count > 0)
        {
            var motion = dealQueue.Dequeue();
            var card = motion.card;
            if (card == null) continue;

            Vector3 origin = card.transform.position;
            card.gameObject.SetActive(true);
            tableAudio?.PlayDeal();
            float elapsed = 0;
            while (elapsed < duration)
            {
                yield return null;
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float eased = 1 - (1 - progress) * (1 - progress);
                card.transform.position = Vector3.Lerp(origin, motion.destination, eased);
            }

            card.transform.position = motion.destination;
            card.SetFaceUp(ShouldShowFace(motion.owner));
            movingCards.Remove(card);
        }
        dealAnimation = null;
    }

    public List<CardData> GetBoardCardData() => new List<CardData>(board);
}
