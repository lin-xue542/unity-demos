using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

//主界面控制器：开场小字呼吸闪烁 + "按任意键开始游戏"的输入判定 + 背景音乐启动 + 加载游戏场景。
//挂载约定：MainScene 的 Canvas 上。加载目标：SampleScene（游戏本体）。
public class MenuController : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI hintText;//"按任意键开始游戏"小字（Inspector 拖引用）
    [SerializeField] private float blinkPeriod = 1.2f;//呼吸周期（秒）：一次完整明暗往返
    [SerializeField] private float alphaMin = 0.25f;//最暗（若隐）
    [SerializeField] private float alphaMax = 1f;//最亮（若现）

    private SettingsPanel settingsPanel;//设置面板：打开期间按键/点击不该开始游戏（Start 里自动找）

    private void Awake()
    {
        BGMPlayer.EnsureInstance();//主界面就要有音乐；之后切到游戏场景是同一段无缝延续
    }

    private void Update()
    {
        //小字呼吸闪烁：正弦在 min~max 之间往返
        if (hintText != null)
        {
            float t = (Mathf.Sin(Time.time * (2f * Mathf.PI / blinkPeriod)) + 1f) * 0.5f;//0~1
            hintText.alpha = Mathf.Lerp(alphaMin, alphaMax, t);
        }

        if (AnyStartInput()) SceneManager.LoadScene("SampleScene");
    }

    private void Start()
    {
        settingsPanel = GetComponentInChildren<SettingsPanel>(true);//面板在 Canvas 子树里（含未激活的）
    }

    //任意键开始的判定：设置面板打开时不开始（面板自己处理点外面=关闭）；键盘任意键；鼠标点任意处——除非点在可交互 UI 上（齿轮等）。
    //背景图与小字的 raycastTarget 都已设 false，画面上唯一能拦截射线的就是齿轮按钮：
    //IsPointerOverGameObject 为真 = 悬在齿轮上 = 不算开始（齿轮自己的 onClick 将来管设置面板）。
    //键盘输入不受鼠标位置影响：按键时哪怕指针恰好停在齿轮上也照样开始。
    private bool AnyStartInput()
    {
        if (settingsPanel != null && settingsPanel.IsOpen) return false;//设置面板开着：此刻的输入属于面板，不属于"开始游戏"
        bool mouseDown = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
        //键盘：anyKeyDown 也会被鼠标按下触发，先把三键排除掉再认"纯键盘"
        bool keyPressed = Input.anyKeyDown && !mouseDown;
        if (keyPressed) return true;
        if (mouseDown)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            return true;
        }
        return false;
    }
}
