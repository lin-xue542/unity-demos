using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 鼠标悬停闪烁：当前聚焦地图里指到的容器箱子或递归箱子，整棵子树一闪一闪。
/// 原理：进入悬停时缓存子树所有渲染器的原颜色，每帧把透明度乘上
/// 0.35~1 的正弦波（Mathf.Abs(Mathf.Sin(Time.time * 5f))）；
/// 移开/换目标/目标被销毁时恢复原色。
/// </summary>
public class HoverBlink
{
    private readonly SceneTree tree;
    private Transform blinkTarget;//正在闪烁的箱子（容器：容器树的根；递归箱：整棵副本树的根）
    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    private readonly List<Color> colors = new List<Color>();//闪烁前的原颜色
    public HoverBlink(SceneTree tree)
    {
        this.tree = tree;
    }

    //每帧调用：worldPoint：鼠标的世界坐标，focusSpace：当前聚焦地图，recursionDepth：当前视角钻进递归箱的层数
    public void Tick(Vector3 worldPoint, Space focusSpace, int recursionDepth)
    {
        //容器箱检测
        ContainerBox cb = tree.PickContainer(focusSpace, worldPoint);
        Transform newTarget = (cb != null) ? tree.GetSpaceRoot(cb.containerId) : null;
        //递归箱检测
        if (newTarget == null) newTarget = tree.GetRecursionBoxView(focusSpace, recursionDepth, worldPoint);
        if (newTarget != null && newTarget == blinkTarget)
        {
            //是同一个目标：不重复捕获，继续脉冲
            ApplyPulse();
            return;
        }
        Restore();
        blinkTarget = newTarget;
        if (blinkTarget == null) return;
        //如果是新物体先加入列表
        renderers.AddRange(blinkTarget.GetComponentsInChildren<SpriteRenderer>(true));
        for (int i = 0; i < renderers.Count; i++) colors.Add(renderers[i].color);
        ApplyPulse();
    }

    //闪烁：在原来颜色的透明度上乘一个 0.35~1 的正弦波
    private void ApplyPulse()
    {
        if (blinkTarget == null) return;
        float factor = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 5f));
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] == null) continue;
            Color c = colors[i];
            renderers[i].color = new Color(c.r, c.g, c.b, c.a * factor);
        }
    }

    //恢复闪烁前的颜色
    private void Restore()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null) renderers[i].color = colors[i];
        }
        renderers.Clear();
        colors.Clear();
        blinkTarget = null;
    }
}
