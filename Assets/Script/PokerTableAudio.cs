using UnityEngine;

public sealed class PokerTableAudio : MonoBehaviour
{
    [SerializeField] private AudioClip deal;
    [SerializeField] private AudioClip check;
    [SerializeField] private AudioClip chips;
    [SerializeField] private AudioClip fold;
    [SerializeField] private AudioClip award;
    [SerializeField, Range(0, 1)] private float volume = 0.65f;

    private AudioSource source;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0;
    }

    internal void PlayDeal() => Play(deal);

    internal void PlayAction(ActionType action)
    {
        switch (action)
        {
            case ActionType.Check: Play(check); break;
            case ActionType.Fold: Play(fold); break;
            default: Play(chips); break;
        }
    }

    internal void PlayAward() => Play(award);

    private void Play(AudioClip clip)
    {
        if (clip != null)
            source.PlayOneShot(clip, volume);
    }
}
