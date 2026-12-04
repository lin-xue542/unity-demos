using System.Collections;
using UnityEngine;
using UnityEngine.UI;

//弹窗面板基类：统一"灰幕 + CanvasGroup 淡入缩放动画 + 点灰幕关闭"的弹出规则。
//子类结构约定（场景里建好，基类自动查找）：
//  根(全屏 stretch, 本组件+CanvasGroup) → Dim(半透明黑 Image+Button) + Panel(面板本体)
//子类 override Awake 补自己的控件接线、override OnOpened 在每次打开时刷新内容。
//隐藏方式=alpha 0 + 关闭射线拦截（不用 SetActive(false)，否则 Awake 不跑、外部按钮无法绑定弹开）。
public abstract class PopPanel : MonoBehaviour
{
    public bool IsOpen { get; protected set; }

    [SerializeField] protected float animSeconds = 0.15f;//弹出/收起动画时长

    protected CanvasGroup group;
    protected RectTransform panelRect;

    protected virtual void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        panelRect = transform.Find("Panel") as RectTransform;

        //灰幕：面板打开时挡住底下界面的半透明遮罩，点灰幕 = 关闭（raycastTarget 保证点击不穿透）
        var dim = transform.Find("Dim");
        Button dimButton = dim != null ? dim.GetComponent<Button>() : null;
        if (dimButton != null) dimButton.onClick.AddListener(Close);

        ApplyClosedState();//初始隐藏：Awake 必须跑完，隐藏不能靠 SetActive(false)
    }

    public virtual void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        group.blocksRaycasts = true;//面板内容可交互
        group.interactable = true;
        StopAllCoroutines();
        StartCoroutine(Tween(true));
        OnOpened();
    }

    public virtual void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        ApplyClosedState();
        StopAllCoroutines();
        StartCoroutine(Tween(false));
    }

    //子类刷新钩子：每次 Open 时调（选关面板用它按解锁状态刷格子）
    protected virtual void OnOpened() { }

    //收起的瞬时状态：透明 + 不拦射线（看不见也点不到）
    protected void ApplyClosedState()
    {
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    //弹出/收起动画：alpha 淡入淡出 + 面板从 0.85 缩放到 1（unscaled，不受游戏时间影响）
    protected IEnumerator Tween(bool open)
    {
        float t = 0f;
        float startAlpha = group.alpha;
        Vector3 startScale = panelRect.localScale;
        Vector3 endScale = Vector3.one * (open ? 1f : 0.85f);
        while (t < animSeconds)
        {
            t += Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float k = Mathf.Clamp01(t / animSeconds);
            group.alpha = Mathf.Lerp(startAlpha, open ? 1f : 0f, k);
            panelRect.localScale = Vector3.Lerp(startScale, endScale, k);
            yield return null;
        }
        group.alpha = open ? 1f : 0f;
        panelRect.localScale = endScale;
    }
}
