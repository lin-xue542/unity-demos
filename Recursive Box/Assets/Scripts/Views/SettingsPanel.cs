using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

//设置面板（主界面）：点右上角齿轮弹出，两条音量滑条（背景音乐/音效），改动即时生效并持久化到 PlayerPrefs。
//面板结构（代码自动查找，Inspector 零拖引用）：
//  SettingsPanel(全屏根, CanvasGroup) → Panel → TitleText / BGMRow[Label+Slider] / SFXRow[Label+Slider] / CloseButton
//隐藏方式=alpha 0 + 关闭射线拦截（不用 SetActive(false)，否则 Awake 不会跑、齿轮绑定无从发生）。
//BGM 滑条：实时改 MusicMgr.ChangeBKMusicValue（主界面当场听见）；SFX 滑条：实时改 MusicMgr.ChangeSoundValue，
//两者同时持久化到 PlayerPrefs（全局音频单例跨场景沿用）。
public class SettingsPanel : MonoBehaviour
{
    public bool IsOpen { get; private set; }

    [SerializeField] private float animSeconds = 0.15f;//弹出/收起动画时长

    private CanvasGroup group;
    private RectTransform panel;
    private Slider bgmSlider;
    private Slider sfxSlider;
    private Button closeButton;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        panel = transform.Find("Panel") as RectTransform;
        bgmSlider = transform.Find("Panel/BGMRow/Slider").GetComponent<Slider>();
        sfxSlider = transform.Find("Panel/SFXRow/Slider").GetComponent<Slider>();
        closeButton = transform.Find("Panel/CloseButton").GetComponent<Button>();

        //齿轮按钮：Canvas 子树里的第一个"面板外"按钮（场景里名为 SettingsButton，嵌在背景 Image 下）；
        //找不到只警告不影响运行
        Button gearButton = null;
        if (transform.parent != null)
        {
            foreach (var b in transform.parent.GetComponentsInChildren<Button>(true))
            {
                if (b.transform.IsChildOf(transform)) continue;//面板自己的按钮（返回）不算
                gearButton = b;
                break;
            }
        }
        if (gearButton != null) gearButton.onClick.AddListener(Open);
        else Debug.LogWarning("SettingsPanel：没在 Canvas 子树里找到齿轮按钮，齿轮点击不会弹面板");

        //滑条与关闭按钮接线
        bgmSlider.onValueChanged.AddListener(OnBgmChanged);
        sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        closeButton.onClick.AddListener(Close);

        //灰幕（面板打开时挡住主界面的半透明遮罩）：点灰幕 = 关闭面板。
        //灰幕自身的射线拦截（raycastTarget=true）保证点击不会穿到主界面上
        var dimGo = transform.Find("Dim");
        Button dimButton = dimGo != null ? dimGo.GetComponent<Button>() : null;
        if (dimButton != null) dimButton.onClick.AddListener(Close);

        //把持久化的值灌进滑条（灌值触发 onValueChanged 会把同样的值再存一遍，无害）
        bgmSlider.value = SettingsStore.GetBGMVolume();
        sfxSlider.value = SettingsStore.GetSFXVolume();

        ApplyClosedState();//初始隐藏：Awake 必须跑完，隐藏不能靠 SetActive(false)
    }

    //注意：点面板外的关闭不走这里——灰幕 Button 的 onClick 统一负责（点灰幕=关闭）

    //滑条回调：实时生效 + 持久化（BGM/音效统一走全局 MusicMgr）
    private void OnBgmChanged(float value)
    {
        MusicMgr.Instance.ChangeBKMusicValue(value);
        SettingsStore.SetBGMVolume(value);
    }

    private void OnSfxChanged(float value)
    {
        MusicMgr.Instance.ChangeSoundValue(value);//全局音效管理器即时生效（跨场景保留）
        SettingsStore.SetSFXVolume(value);
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        group.blocksRaycasts = true;//面板内容可交互
        group.interactable = true;
        StopAllCoroutines();
        StartCoroutine(Tween(true));
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        ApplyClosedState();
        StopAllCoroutines();
        StartCoroutine(Tween(false));
    }

    //收起的瞬时状态：透明 + 不拦射线（看不见也点不到）
    private void ApplyClosedState()
    {
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    //弹出/收起动画：alpha 淡入淡出 + 面板从 0.85 缩放到 1（unscaled，不受游戏时间影响）
    private IEnumerator Tween(bool open)
    {
        float t = 0f;
        float startAlpha = group.alpha;
        Vector3 startScale = panel.localScale;
        Vector3 endScale = Vector3.one * (open ? 1f : 0.85f);
        while (t < animSeconds)
        {
            t += Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float k = Mathf.Clamp01(t / animSeconds);
            group.alpha = Mathf.Lerp(startAlpha, open ? 1f : 0f, k);
            panel.localScale = Vector3.Lerp(startScale, endScale, k);
            yield return null;
        }
        group.alpha = open ? 1f : 0f;
        panel.localScale = endScale;
    }
}
