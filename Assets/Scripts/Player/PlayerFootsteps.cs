using UnityEngine;

[RequireComponent(typeof(Animator), typeof(AudioSource))]
public sealed class PlayerFootsteps : MonoBehaviour
{
    [SerializeField] private AudioClip[] clips;
    private readonly System.Random variation = new System.Random();
    private Animator animator;
    private AudioSource source;
    private int lastBeat = -1;
    private int lastClip = -1;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        source = GetComponent<AudioSource>();
        source.volume = 0.23f;
        source.spatialBlend = 0.75f;
        source.priority = 148;
        if (clips != null)
            clips = System.Array.FindAll(clips, clip => clip != null);
    }

    private void LateUpdate()
    {
        if (clips == null || clips.Length == 0 || !animator.GetBool("IsMoving"))
        {
            lastBeat = -1;
            return;
        }

        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName("Sprint"))
        {
            lastBeat = -1;
            return;
        }

        int beat = Mathf.FloorToInt(state.normalizedTime * 2f);
        if (beat == lastBeat)
            return;
        lastBeat = beat;

        int choices = lastClip < 0 || clips.Length == 1 ? clips.Length : clips.Length - 1;
        int index = variation.Next(choices);
        if (clips.Length > 1 && lastClip >= 0 && index >= lastClip)
            index++;
        lastClip = index;
        source.pitch = 0.94f + (float)variation.NextDouble() * 0.12f;
        source.PlayOneShot(clips[index], 0.70f + (float)variation.NextDouble() * 0.27f);
    }
}
