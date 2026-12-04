using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 递归箱传送动画：走出/走进地图边界时，每一层副本里的同一实体，各派一个一次性飞行替身，同步播同一段动画：
/// 走出=从本层出口格放大边长倍飞向上一层的"箱旁落点"；
/// 走进=逆操作，从上一层的箱旁缩小飞回本层的"边界缺口格"。
/// 播完销毁替身，落点由各层迷你实体无缝接手（每个替身的终点=对应层迷你实体的落位）。
/// </summary>
public class TeleportFX
{
    #region 字段与构造
    private readonly Transform parent;//飞行替身的父节点（视图根，世界坐标不受镜头缩放影响）
    private readonly GameObject playerPrefab;
    private readonly GameObject boxPrefab;
    private readonly SceneTree tree;
    private readonly float duration;
    private readonly List<GameObject> flyers = new List<GameObject>();//飞行中的替身（每层副本各一个：同一段动画每个尺度各演一遍）
    private Vector3[] fromWorld, toWorld;//各层替身的起点/终点世界坐标（播放时一次性算死——传送期间镜头和地图都不动，不会失效）
    private float[] fromScale, toScale;//各层替身的起点/终点尺寸（飞行中的放大/缩小就靠它插值）
    private float timer;//已经播了多久
    private bool playing;

    public TeleportFX(Transform parent, GameObject playerPrefab, GameObject boxPrefab, SceneTree tree, float duration)
    {
        this.parent = parent;
        this.playerPrefab = playerPrefab;
        this.boxPrefab = boxPrefab;
        this.tree = tree;
        this.duration = duration;
    }
    #endregion

    #region 播放控制（Play → Tick → Stop）
    //是否还在播放（GameView.TeleportAnim 等它播完，再让各层迷你实体落位接手）
    public bool IsPlaying
    {
        get { return playing; }
    }

    //开始播放：第 1..N 层副本各一个替身，同一时长同步插值
    //isEnter=false（走出地图）：本层 fromPos 出口格 → 上一层 toPos 落点，放大边长倍；
    //isEnter=true（走进箱子）：上一层 fromPos 箱旁 → 本层 toPos 缺口格，缩小——走出地图的逆操作
    public void Play(bool isBox, bool isEnter, Vector2Int fromPos, Vector2Int toPos)
    {
        Stop();
        int n = tree.RecursionLayerCount;
        fromWorld = new Vector3[n];
        toWorld = new Vector3[n];
        fromScale = new float[n];
        toScale = new float[n];
        GameObject prefab = isBox ? boxPrefab : playerPrefab;
        //每层替身的飞行区间（深度配对）：走出 = 本层缺口格(k) → 上一层箱旁落点(k-1)；
        //走进 = 把深度配对 k↔k-1 互换，从上一层箱旁(k-1) → 本层缺口格(k)——正好是走出的逆动画
        for (int k = 1; k <= n; k++)
        {
            int fd = isEnter ? k - 1 : k;
            int td = isEnter ? k : k - 1;
            fromWorld[k - 1] = tree.RecursionCellWorld(fd, fromPos);
            toWorld[k - 1] = tree.RecursionCellWorld(td, toPos);
            fromScale[k - 1] = tree.RecursionCellScale(fd);
            toScale[k - 1] = tree.RecursionCellScale(td);
            GameObject flyer = UnityEngine.Object.Instantiate(prefab, parent);
            SceneTree.ApplySorting(flyer, SceneTree.DynamicLayerName, SceneTree.FlyerOrder);//替身：动态层最顶，飞行演出恒在一切之上
            flyer.transform.position = fromWorld[k - 1];
            flyer.transform.localScale = Vector3.one * fromScale[k - 1];
            flyers.Add(flyer);
        }
        timer = 0f;
        playing = true;
    }

    //每帧推进：起终点世界坐标固定——传送期间镜头和地图都不动
    public void Tick()
    {
        if (!playing) return;
        timer += Time.deltaTime;
        float k = Mathf.Clamp01(timer / Mathf.Max(duration, 0.0001f));
        for (int i = 0; i < flyers.Count; i++)
        {
            if (flyers[i] == null) continue;
            flyers[i].transform.position = Vector3.Lerp(fromWorld[i], toWorld[i], k);
            flyers[i].transform.localScale = Vector3.one * Mathf.Lerp(fromScale[i], toScale[i], k);
        }
        if (k >= 1f) Stop();
    }

    //销毁所有替身（播完/中断时）
    public void Stop()
    {
        for (int i = 0; i < flyers.Count; i++)
        {
            if (flyers[i] != null) UnityEngine.Object.Destroy(flyers[i]);
        }
        flyers.Clear();
        playing = false;
    }
    #endregion
}
