using UnityEngine;
using TMPro;

/// <summary>
/// 左侧操作提示小字（UI 版）：GameCanvas 下的三行 TextMeshProUGUI（移动方式/回溯/重新开始），
/// 呼吸闪烁与主界面开场小字同款（正弦 alpha 在 min~max 往返）。
/// 放在 Overlay Canvas 里=UI 的一部分，恒在一切游戏物体之上，不受镜头转场/聚焦影响。
/// </summary>
public class WorldHints : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI[] lines;//三行小字（上/中/下，Inspector 拖引用）
    [SerializeField] private float blinkPeriod = 1.2f;//呼吸周期（秒）：一次完整明暗往返（与主界面一致）
    [SerializeField] private float alphaMin = 0.25f;//最暗（若隐）
    [SerializeField] private float alphaMax = 1f;//最亮（若现）

    //帧更新统一交给 MonoMgr：Awake 注册、OnDestroy 注销（MonoMgr 过场景保留，不注销会悬空引用）
    private void Awake()
    {
        MonoMgr.Instance.AddUpdateListener(UpdateDrive);
    }

    private void OnDestroy()
    {
        //场景关闭时 MonoMgr 可能已先被销毁：判空后再注销，避免关闭过程中触发单例重建
        MonoMgr mono = MonoMgr.Instance;
        if (mono != null) mono.RemoveUpdateListener(UpdateDrive);
    }

    private void UpdateDrive()
    {
        //呼吸闪烁（与 MenuController 同公式）
        if (lines == null) return;
        float t = (Mathf.Sin(Time.time * (2f * Mathf.PI / blinkPeriod)) + 1f) * 0.5f;
        float a = Mathf.Lerp(alphaMin, alphaMax, t);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != null) lines[i].alpha = a;
        }
    }
}
