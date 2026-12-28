using System.Collections;
using UnityEngine;

public class ClearedSweet : MonoBehaviour
{
    public AnimationClip clearAnimation;  //消除动画的引用
    private bool isClearing;//是否是正在清除的糖果
    public bool IsClearing { get => isClearing; }
    public AudioClip destoryAudio;//消除糖果的声音
    [Tooltip("消除动画的播放时长上限，避免与新落下的糖果重叠太久")]
    public float maxClearDuration = 0.35f;

    public virtual void Clear()
    {
        if (isClearing) return;
        isClearing = true;
        StartCoroutine(ClearCoroutine());
    }

    private IEnumerator ClearCoroutine()
    {
        Animator animator = GetComponent<Animator>();
        if (destoryAudio != null && GameSettings.SfxEnabled)
        {
            AudioSource.PlayClipAtPoint(destoryAudio, transform.position, 0.3f);
        }

        if (animator != null && clearAnimation != null)
        {
            float clipLength = Mathf.Max(0.01f, clearAnimation.length);
            float duration = Mathf.Min(clipLength, Mathf.Max(0.05f, maxClearDuration));
            animator.speed = clipLength / duration;
            animator.Play(clearAnimation.name, 0, 0f);
            yield return new WaitForSeconds(duration);
        }

        Destroy(gameObject);
    }
}
