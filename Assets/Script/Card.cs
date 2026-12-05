using UnityEngine;

public class Card : MonoBehaviour
{
    public CardData cardData;
    private SpriteRenderer front;
    private SpriteRenderer back;

    private void Awake()
    {
        front = transform.GetChild(0).GetComponent<SpriteRenderer>();
        back = transform.GetChild(1).GetComponent<SpriteRenderer>();
        cardData.cardImage = front.sprite;
    }

    public void Initialize(CardData data)
    {
        cardData = data;
        front.sprite = data.cardImage;
    }

    internal void SetFaceUp(bool faceUp)
    {
        front.enabled = faceUp;
        back.enabled = !faceUp;
    }
}
