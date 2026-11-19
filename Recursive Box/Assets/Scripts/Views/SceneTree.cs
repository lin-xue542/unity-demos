using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 场景树：把所有空间渲染成一棵递归树，并负责这棵树的构建与维护。
/// MainWorld 为根按 1:1 渲染；每个容器格子里按 1/边长 递归渲染内部地图
/// （容器里还有容器就继续递归，箱子外观=它内部地图的墙缺口）。
/// 同时提供：格子↔世界坐标换算、聚焦地图格子拾取、每个空间的配色主题。
/// </summary>
public class SceneTree
{
    //每个空间的渲染信息
    public class SpaceView
    {
        public Space space;
        public Transform root;
        public float tileScale;//每格多大（根空间=1，每嵌套一层÷边长）
        public List<GameObject> boxObjs = new List<GameObject>();//普通箱子实体
    }

    private readonly Transform worldRoot;//整棵树的根（镜头转场通过缩放/平移它实现）
    private readonly Dictionary<string, SpaceView> spaceViews = new Dictionary<string, SpaceView>();
    private readonly GameObject puBoxPrefab;
    private readonly GameObject wallPrefab;
    private readonly GameObject needBoxPrefab;
    private readonly GameObject needPlayerPrefab;

    public SceneTree(Transform parent, GameObject puBoxPrefab, GameObject wallPrefab, GameObject needBoxPrefab, GameObject needPlayerPrefab)
    {
        this.puBoxPrefab = puBoxPrefab;
        this.wallPrefab = wallPrefab;
        this.needBoxPrefab = needBoxPrefab;
        this.needPlayerPrefab = needPlayerPrefab;
        worldRoot = new GameObject("WorldRoot").transform;
        worldRoot.SetParent(parent);
    }

    //整棵树的根：镜头转场通过缩放/平移它实现
    public Transform Root
    {
        get { return worldRoot; }
    }

    //整棵场景树重建
    public void BuildScene(GameState state)
    {
        for (int i = worldRoot.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.Destroy(worldRoot.GetChild(i).gameObject);
        }
        spaceViews.Clear();
        if (state == null || !state.spaces.ContainsKey("MainWorld")) return;
        BuildSpace(state, state.spaces["MainWorld"], worldRoot, Vector3.zero, 1f, 0);
    }

    //有没有容器换到了别的空间里（被推入/推出另一个容器）——遇到就整棵树重建
    public bool AnyContainerChangedSpace()
    {
        foreach (SpaceView sv in spaceViews.Values)
        {
            for (int i = 0; i < sv.space.containerBoxList.Count; i++)
            {
                string innerId = sv.space.containerBoxList[i].containerId;
                if (spaceViews.ContainsKey(innerId) && spaceViews[innerId].root.parent != sv.root) return true;
            }
        }
        return false;
    }

    //同步所有空间的动态物体；forceSpaces 里的空间强制重摆箱子（被跨空间移动影响到）
    //stepDuration：本步移动的统一时长（0=各物体用默认时长），跨空间步要和幽灵箱同步节奏
    public void SyncAll(GameState state, HashSet<string> forceSpaces, float stepDuration)
    {
        foreach (SpaceView sv in spaceViews.Values)
        {
            SyncSpace(sv, forceSpaces != null && forceSpaces.Contains(sv.space.spaceId), stepDuration);
        }
    }

    //同步一个空间：箱子重摆/滑动 + 目标点边框 + 容器（子空间根）位置
    private void SyncSpace(SpaceView sv, bool forceRebuild, float stepDuration)
    {
        Space sp = sv.space;
        //箱子：数量变了（被推进/推出这张图）或强制重摆
        if (forceRebuild || sp.boxPositions.Count != sv.boxObjs.Count)
        {
            for (int i = 0; i < sv.boxObjs.Count; i++) UnityEngine.Object.Destroy(sv.boxObjs[i]);
            sv.boxObjs.Clear();
            for (int i = 0; i < sp.boxPositions.Count; i++)
            {
                GameObject obj = UnityEngine.Object.Instantiate(puBoxPrefab, sv.root);
                obj.transform.localPosition = CellLocal(sp, sp.boxPositions[i], sv.tileScale);
                obj.transform.localScale = Vector3.one * sv.tileScale;
                sv.boxObjs.Add(obj);
            }
        }
        else
        {
            for (int i = 0; i < sv.boxObjs.Count; i++)
            {
                sv.boxObjs[i].GetComponent<MoveBox>().MoveTo(CellLocal(sp, sp.boxPositions[i], sv.tileScale), stepDuration);
            }
        }
        //箱子站上 NeedBox 目标点 → 显示边框
        for (int i = 0; i < sv.boxObjs.Count; i++)
        {
            Vector2Int bp = sp.boxPositions[i];
            SetOutlineActive(sv.boxObjs[i], MapTileDic.GetTileType(sp.oneMap[bp.x][bp.y]) == TileType.NeedBox);
        }
        //容器箱子：它的"外观"就是子空间的根，挂在本空间对应格上
        for (int i = 0; i < sp.containerBoxList.Count; i++)
        {
            string innerId = sp.containerBoxList[i].containerId;
            if (spaceViews.ContainsKey(innerId))
            {
                spaceViews[innerId].root.GetComponent<MoveBox>().MoveTo(CellLocal(sp, sp.containerBoxList[i].position, sv.tileScale), stepDuration);
            }
        }
    }

    //某空间某格当前的"世界坐标"（考虑整棵树此刻的缩放，转场中每帧算也准确）
    public Vector3 CellWorld(Space space, Vector2Int cell)
    {
        if (space == null || !spaceViews.ContainsKey(space.spaceId)) return Vector3.zero;
        SpaceView sv = spaceViews[space.spaceId];
        return sv.root.TransformPoint(CellLocal(space, cell, sv.tileScale));
    }

    //某空间一格当前的"世界大小"
    public float CellWorldScale(Space space)
    {
        if (space == null || !spaceViews.ContainsKey(space.spaceId)) return 1f;
        SpaceView sv = spaceViews[space.spaceId];
        return sv.root.lossyScale.x * sv.tileScale;
    }

    //把某个空间的实体箱子显示/隐藏（箱子穿梭交棒用）
    public bool TryGetBoxObject(string spaceId, Vector2Int cell, out GameObject obj)
    {
        obj = null;
        if (!spaceViews.ContainsKey(spaceId)) return false;
        SpaceView sv = spaceViews[spaceId];
        int idx = sv.space.boxPositions.IndexOf(cell);
        if (idx < 0 || idx >= sv.boxObjs.Count) return false;
        obj = sv.boxObjs[idx];
        return true;
    }

    //某空间的渲染根（不存在返回 null）
    public Transform GetSpaceRoot(string spaceId)
    {
        return spaceViews.ContainsKey(spaceId) ? spaceViews[spaceId].root : null;
    }

    //当前聚焦地图里，世界坐标 worldPoint 处的容器箱子（只认当前地图直接的容器）
    public ContainerBox PickContainer(Space focusSpace, Vector3 worldPoint)
    {
        if (focusSpace == null || !spaceViews.ContainsKey(focusSpace.spaceId)) return null;
        SpaceView sv = spaceViews[focusSpace.spaceId];
        Vector3 local = sv.root.InverseTransformPoint(worldPoint);
        int col = Mathf.RoundToInt(local.x / sv.tileScale + (sv.space.width - 1) / 2f);
        int row = Mathf.RoundToInt((sv.space.height - 1) / 2f - local.y / sv.tileScale);
        if (row < 0 || row >= sv.space.height || col < 0 || col >= sv.space.width) return null;
        ContainerBox cb = sv.space.GetContainerBox(new Vector2Int(row, col));
        if (cb == null || !spaceViews.ContainsKey(cb.containerId)) return null;
        return cb;
    }

    //开关物体上的 outLine 边框子物体（箱子/玩家站上目标点时显示）
    public void SetOutlineActive(GameObject obj, bool on)
    {
        Transform outline = obj.transform.Find("outLine");
        if (outline == null) return;
        if (outline.gameObject.activeSelf != on) outline.gameObject.SetActive(on);
    }

    //递归渲染一个空间：挂到 parent 下，每格 tileScale 大小；容器格子里递归渲染内部地图
    private void BuildSpace(GameState state, Space space, Transform parent, Vector3 localPos, float tileScale, int depth)
    {
        GameObject rootGo = new GameObject("Space_" + space.spaceId);
        rootGo.transform.SetParent(parent, false);
        rootGo.transform.localPosition = localPos;
        rootGo.AddComponent<MoveBox>();//容器被推动时，整棵子树跟着平滑移动
        SpaceView sv = new SpaceView();
        sv.space = space;
        sv.root = rootGo.transform;
        sv.tileScale = tileScale;
        spaceViews[space.spaceId] = sv;
        //静态层：地板 + 墙 + 目标点（容器格子上不画，内部地图会正好盖在那格上）
        //每个空间有专属配色（地板/墙），不同容器箱子一眼就能区分
        Color[] theme = GetSpaceTheme(space.spaceId);
        for (int row = 0; row < space.height; row++)
        {
            for (int col = 0; col < space.width; col++)
            {
                Vector2Int cell = new Vector2Int(row, col);
                TileType t = MapTileDic.GetTileType(space.oneMap[row][col]);
                //地板：每一格都铺（含目标点/缺口/容器格子底下，垫在最底层）
                GameObject floorObj = UnityEngine.Object.Instantiate(wallPrefab, sv.root);
                floorObj.transform.localPosition = CellLocal(space, cell, tileScale);
                floorObj.transform.localScale = Vector3.one * tileScale;
                floorObj.GetComponent<SpriteRenderer>().color = theme[0];
                floorObj.GetComponent<SpriteRenderer>().sortingOrder = -10;
                GameObject prefab = null;
                if (t == TileType.Wall) prefab = wallPrefab;
                else if (t == TileType.NeedBox) prefab = needBoxPrefab;
                else if (t == TileType.NeedPlayer) prefab = needPlayerPrefab;
                if (prefab != null)
                {
                    GameObject obj = UnityEngine.Object.Instantiate(prefab, sv.root);
                    obj.transform.localPosition = CellLocal(space, cell, tileScale);
                    obj.transform.localScale = Vector3.one * tileScale;
                    if (t == TileType.Wall) obj.GetComponent<SpriteRenderer>().color = theme[1];
                }
            }
        }
        //动态层：普通箱子
        for (int i = 0; i < space.boxPositions.Count; i++)
        {
            GameObject obj = UnityEngine.Object.Instantiate(puBoxPrefab, sv.root);
            obj.transform.localPosition = CellLocal(space, space.boxPositions[i], tileScale);
            obj.transform.localScale = Vector3.one * tileScale;
            sv.boxObjs.Add(obj);
        }
        //容器：格子里递归渲染内部地图（套娃上限 8 层，防环状包含无限递归）
        for (int i = 0; i < space.containerBoxList.Count; i++)
        {
            ContainerBox cb = space.containerBoxList[i];
            if (!state.spaces.ContainsKey(cb.containerId)) continue;
            if (depth >= 8)
            {
                Debug.LogWarning("递归渲染超过 8 层，" + cb.containerId + " 往下不再画");
                continue;
            }
            Space inner = state.spaces[cb.containerId];
            float innerScale = tileScale / Mathf.Max(inner.width, inner.height);
            BuildSpace(state, inner, sv.root, CellLocal(space, cb.position, tileScale), innerScale, depth + 1);
        }
    }

    //某格在空间根下的局部坐标
    private Vector3 CellLocal(Space space, Vector2Int logicPos, float tileScale)
    {
        float x = (logicPos.y - (space.width - 1) / 2f) * tileScale;
        float y = ((space.height - 1) / 2f - logicPos.x) * tileScale;
        return new Vector3(x, y, 0);
    }

    //每种容器箱子的内部配色：编号 1~9 → 红橙黄绿青蓝紫黑白
    //[0]=地板（空气）色，[1]=墙色（墙比地板亮，保持层次）；主地图和未定义编号用默认蓝
    private Color[] GetSpaceTheme(string spaceId)
    {
        switch (spaceId)
        {
            case "1": return new Color[] { new Color(0.45f, 0.16f, 0.16f), new Color(1.00f, 0.35f, 0.30f) };//红
            case "2": return new Color[] { new Color(0.50f, 0.28f, 0.10f), new Color(1.00f, 0.62f, 0.15f) };//橙
            case "3": return new Color[] { new Color(0.50f, 0.42f, 0.08f), new Color(1.00f, 0.90f, 0.25f) };//黄
            case "4": return new Color[] { new Color(0.12f, 0.42f, 0.20f), new Color(0.35f, 0.90f, 0.45f) };//绿
            case "5": return new Color[] { new Color(0.10f, 0.38f, 0.38f), new Color(0.30f, 0.90f, 0.85f) };//青
            case "6": return new Color[] { new Color(0.13f, 0.25f, 0.55f), new Color(0.35f, 0.60f, 1.00f) };//蓝
            case "7": return new Color[] { new Color(0.32f, 0.14f, 0.45f), new Color(0.70f, 0.40f, 1.00f) };//紫
            case "8": return new Color[] { new Color(0.12f, 0.12f, 0.14f), new Color(0.45f, 0.45f, 0.50f) };//黑
            case "9": return new Color[] { new Color(0.55f, 0.57f, 0.60f), new Color(0.95f, 0.97f, 1.00f) };//白
            default: return new Color[] { new Color(0.20f, 0.40f, 0.70f), new Color(0.208f, 0.545f, 1.00f) };//默认（主地图）
        }
    }
}
