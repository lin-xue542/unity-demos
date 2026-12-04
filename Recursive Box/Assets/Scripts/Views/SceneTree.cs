using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 场景树：把所有空间渲染成一棵递归树，并负责这棵树的构建与维护。
/// MainWorld 为根按 1:1 渲染；每个容器格子里按 1/边长 递归渲染内部地图
/// （容器里还有容器就继续递归，箱子外观=它内部地图的墙缺口）。
/// 递归箱子格子里按 1/边长 渲染"本地图自己"的展示副本（套娃到深度上限为止），
/// 副本不进 spaceViews（同一空间可渲染多次），由 SyncAll 用同一份数据同步。
/// 同时提供：格子与世界坐标换算、聚焦地图格子拾取、每个空间的配色主题。
/// 渲染层级总规则（全项目唯一定义处，见字段区的常量与 ApplySorting）：
/// 静态层放主地图死物（地板/墙/目标），动态层放一切会动的物体（箱子/玩家/容器子树/递归副本树/幽灵/替身），
/// 动态层永远整体画在静态层之上；动态层内部再按嵌套深度分 order。
/// </summary>
public class SceneTree
{
    //每个空间的渲染信息
    public class SpaceView
    {
        public Space space;
        public Transform root;
        public float tileScale;//每格多大（根空间=1，每嵌套一层÷边长）
        public int depth;//本空间视图的嵌套深度（主视图=0）：重摆箱子时按它算动态层的 order
        public List<GameObject> boxObjs = new List<GameObject>();//普通箱子实体
        public GameObject outlineObj;//本子树的"目标达成"边框（容器箱/递归箱压上 N 时显示的 Outline 预制体实例；主视图为 null）
        public Dictionary<Vector2Int, GameObject> needObjs = new Dictionary<Vector2Int, GameObject>();//目标格(N/U)预制体实体：被实体压住时隐藏，避免两者重叠渲染
        public Transform recursionContentRoot;//递归箱格子上挂的整棵副本树根（本空间没有递归箱则为 null）
        public GameObject playerObj;//本层的迷你玩家实体（只有递归副本层有；主视图的玩家是挂在视图根下的全局实体）
    }
    #region 字段与构造
    private readonly Transform worldRoot;//整棵树的根（镜头转场通过缩放/平移它实现）
    private readonly Dictionary<string, SpaceView> spaceViews = new Dictionary<string, SpaceView>();//正式层：每个空间只渲染一次，按空间ID索引
    private readonly List<SpaceView> recursionLayers = new List<SpaceView>();//递归箱的各层展示副本（同一空间渲染多次，不进 spaceViews）
    private const int MaxRecursionDepth = 5;//递归箱渲染层数上限

    //====渲染层级总规则（全项目唯一的层级定义处，其余视图服务只引用这里的常量和方法）====
    //SortingLayer 两大层（ProjectSettings/TagManager 里定义，DynamicLayer 的排序在 Default 之上）：
    //  Default      = 静态层：只有主地图的"死物"——地板(order -10)、墙(order 0)、目标格N/U(order 0)
    //  DynamicLayer = 动态层：一切"会动的东西"——普通箱子、迷你玩家、容器整棵子树(含其内部的地板/墙/目标，
    //               整棵树会动)、递归副本树、全局玩家实体、幽灵箱、传送替身。
    //               动态层永远整体画在静态层之上：箱子/玩家/容器/递归箱压上 N、U 目标格时确定性盖住目标，
    //               不再有"同层同序重叠顺序未定义"的穿帮（目标格图案透在箱子上、容器变色等 bug 的根源）
    //动态层内部的 OrderInLayer 按嵌套深度分层（动态层内部也有"子树套子树"的重叠，深度高的在上）：
    //  子树地板=-10+depth、子树墙/目标格=0+depth、箱子/迷你玩家=10+depth（比同空间目标格高10=压住目标）、
    //  全局玩家实体=20、幽灵箱=30、传送替身=40（演出物恒在实体之上）
    public const string StaticLayerName = "Default";
    public const string DynamicLayerName = "DynamicLayer";
    public const int PlayerOrder = 20;//全局玩家实体（PlayerVisual 创建）
    public const int GhostOrder = 30;//跨空间幽灵箱（BoxShuttle 创建）
    public const int FlyerOrder = 40;//传送飞行替身（TeleportFX 创建）

    //把一个物体（连同所有子渲染器）整体放进指定层、把"主体"（根上的渲染器）平移到指定 order。
    //物体内部各部件不重新分配 order，只随主体平移——预制体内部设计好的相对层级原样保留：
    //  眼睛 Circle/Circle(1)（主体+100）恒画在主体之上、outLine（主体-1）恒画在主体之下。
    //（此前把子渲染器统一赋同值曾把眼睛的层级抹掉，眼睛翻到主体下面看不见——不要动物体内部的相对层级）
    public static void ApplySorting(GameObject obj, string layer, int order)
    {
        SpriteRenderer[] rs = obj.GetComponentsInChildren<SpriteRenderer>(true);
        if (rs.Length == 0) return;
        //基准=根物体自己渲染器的当前 order（根没有渲染器就用第一个子渲染器的）
        SpriteRenderer baseSR = obj.GetComponent<SpriteRenderer>();
        if (baseSR == null) baseSR = rs[0];
        int delta = order - baseSR.sortingOrder;//整体平移量
        for (int i = 0; i < rs.Length; i++)
        {
            rs[i].sortingLayerName = layer;
            rs[i].sortingOrder = rs[i].sortingOrder + delta;
        }
    }
    private readonly GameObject puBoxPrefab;
    private readonly GameObject wallPrefab;//墙和空气都用这个表示（颜色不同）
    private readonly GameObject needBoxPrefab;
    private readonly GameObject needPlayerPrefab;
    private readonly GameObject playerPrefab;//迷你玩家实体（递归箱各层副本里渲染的玩家）
    private readonly GameObject outlinePrefab;//容器/递归箱压上 N 时的边框预制体（动态挂到子树 root 上）

    //构造：记下预制体引用；并在视图根下新建空物体 WorldRoot 当整棵地图树的根（镜头转场=缩放/平移它）
    public SceneTree(Transform parent, GameObject puBoxPrefab, GameObject wallPrefab, GameObject needBoxPrefab, GameObject needPlayerPrefab, GameObject playerPrefab, GameObject outlinePrefab)
    {
        this.puBoxPrefab = puBoxPrefab;
        this.wallPrefab = wallPrefab;
        this.needBoxPrefab = needBoxPrefab;
        this.needPlayerPrefab = needPlayerPrefab;
        this.playerPrefab = playerPrefab;
        this.outlinePrefab = outlinePrefab;
        worldRoot = new GameObject("WorldRoot").transform;
        worldRoot.SetParent(parent);
    }

    //属性：返回根（用于平移/视野）
    public Transform Root
    {
        get { return worldRoot; }
    }
    #endregion

    #region 构建整棵场景树（BuildScene → BuildSpace 递归渲染）
    //整棵场景树：清空重建 → BuildSpace 递归
    public void BuildScene(GameState state)
    {
        //清空树
        for (int i = worldRoot.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.Destroy(worldRoot.GetChild(i).gameObject);
        }
        //清空渲染信息
        spaceViews.Clear();
        recursionLayers.Clear();
        //意外情况保护
        if (state == null || !state.spaces.ContainsKey("MainWorld")) return;
        //创建空间（主视图的地图死物=静态层；一切递归子树=动态层）
        BuildSpace(state, state.spaces["MainWorld"], worldRoot, Vector3.zero, 1f, 0, false, false);
        //开局先把目标格显隐同步到位（关卡初始数据里就可能压着目标格）
        UpdateNeedTargets(state);
        //开局先同步容器/递归箱的边框显隐（初始就可能压在 N 上）
        SyncOutlineStates();
    }

    //有没有容器换到了别的空间里（被推入/推出另一个容器）——遇到就整棵树重建
    public bool AnyContainerChangedSpace()
    {
        foreach (SpaceView sv in spaceViews.Values)
        {
            for (int i = 0; i < sv.space.containerBoxList.Count; i++)
            {
                string innerId = sv.space.containerBoxList[i].containerId;
                //如果spaceviews记录的空间树根的父物体不是实际父物体（发生了空间转变）
                if (spaceViews.ContainsKey(innerId) && spaceViews[innerId].root.parent != sv.root) return true;
            }
        }
        return false;
    }

    //递归渲染一个空间（容器箱子，递归箱子同步渲染）
    //isRecursionCopy=true 表示这是递归箱格子里的"展示副本"
    //dynamicTree=true 表示本空间挂在会动的子树上（容器/递归箱内部）——它的"地图死物"也必须进动态层跟着走
    //参数表：（state,要渲染的空间，该空间的父物体，该空间的相对位置，空间大小，递归深度，是否是递归箱渲染，是否挂在会动的子树上）
    private Transform BuildSpace(GameState state, Space space, Transform parent, Vector3 localPos, float tileScale, int depth, bool isRecursionCopy, bool dynamicTree)
    {
        //建一个空物体表示新空间的根
        GameObject rootGo = new GameObject("Space_" + space.spaceId + (isRecursionCopy ? "_Copy" : ""));
        rootGo.transform.SetParent(parent, false);
        rootGo.transform.localPosition = localPos;
        rootGo.AddComponent<MoveBox>();//容器/递归箱被推动时，空间跟着平滑移动
        //保存渲染信息
        SpaceView sv = new SpaceView();
        sv.space = space;
        sv.root = rootGo.transform;
        sv.tileScale = tileScale;
        sv.depth = depth;
        //确定渲染模式
        if (isRecursionCopy) recursionLayers.Add(sv);//递归渲染
        else spaceViews[space.spaceId] = sv;//容器渲染
        //静态物体渲染
        //静态层：地板 + 墙 + 目标点（容器箱不画）
        //每个空间有专属配色（地板/墙）
        Color[] theme = GetSpaceTheme(space.spaceId);
        //本空间的"地图死物"进哪个层：主视图=静态层；挂在容器/递归子树上=动态层（整棵树会动，死物也要跟着走）
        string staticLayer = dynamicTree ? DynamicLayerName : StaticLayerName;
        for (int row = 0; row < space.height; row++)
        {
            for (int col = 0; col < space.width; col++)
            {
                //渲染每一格
                Vector2Int cell = new Vector2Int(row, col);
                TileType t = MapTileDic.GetTileType(space.oneMap[row][col]);
                //渲染空气
                GameObject floorObj = UnityEngine.Object.Instantiate(wallPrefab, sv.root);
                floorObj.transform.localPosition = CellLocal(space, cell, tileScale);
                floorObj.transform.localScale = Vector3.one * tileScale;//初始tileScale==1
                floorObj.GetComponent<SpriteRenderer>().color = theme[0];//空气颜色
                //地板按嵌套深度分层（order=-10+depth）：动态层内部"子树套子树"（容器2嵌在容器1里）时，
                //深度高的子树地板恒在上——同层同序重叠的顺序未定义问题从根上消除（曾经的"容器染色"bug）
                ApplySorting(floorObj, staticLayer, -10 + depth);
                GameObject prefab = null;
                if (t == TileType.Wall) prefab = wallPrefab;//如果是墙
                else if (t == TileType.NeedBox) prefab = needBoxPrefab;
                else if (t == TileType.NeedPlayer) prefab = needPlayerPrefab;
                if (prefab != null)//如果不是空气
                {
                    GameObject obj = UnityEngine.Object.Instantiate(prefab, sv.root);
                    obj.transform.localPosition = CellLocal(space, cell, tileScale);
                    obj.transform.localScale = Vector3.one * tileScale;
                    if (t == TileType.Wall) obj.GetComponent<SpriteRenderer>().color = theme[1];//如果是墙要更改颜色
                    //墙/目标格和地板同一层；order=0+depth 恒比地板(-10+depth)高
                    ApplySorting(obj, staticLayer, 0 + depth);
                    //目标格登记进 needObjs：每步同步时检测"上面有没有实体"来显隐
                    if (t == TileType.NeedBox || t == TileType.NeedPlayer) sv.needObjs[cell] = obj;
                }
            }
        }
        //普通箱子：恒在动态层（会动）；order=10+depth 比同空间的目标格(0+depth)恒高10——箱子压上N时确定性盖住目标格
        for (int i = 0; i < space.boxPositions.Count; i++)
        {
            GameObject obj = UnityEngine.Object.Instantiate(puBoxPrefab, sv.root);
            obj.transform.localPosition = CellLocal(space, space.boxPositions[i], tileScale);
            obj.transform.localScale = Vector3.one * tileScale;
            ApplySorting(obj, DynamicLayerName, 10 + depth);
            sv.boxObjs.Add(obj);
        }
        //迷你玩家渲染（是递归副本才渲染）
        if (isRecursionCopy)
        {
            GameObject pObj = UnityEngine.Object.Instantiate(playerPrefab, sv.root);
            pObj.transform.localPosition = CellLocal(space, space.playerPos, tileScale);
            pObj.transform.localScale = Vector3.one * tileScale;
            ApplySorting(pObj, DynamicLayerName, 10 + depth);//迷你玩家：动态层，和普通箱子同级
            if (pObj.GetComponent<MoveBox>() == null) pObj.AddComponent<MoveBox>();//迷你玩家和箱子一样按格滑动
            sv.playerObj = pObj;
        }
        //容器箱子渲染
        for (int i = 0; i < space.containerBoxList.Count; i++)
        {
            ContainerBox cb = space.containerBoxList[i];
            //安全性测试
            if (!state.spaces.ContainsKey(cb.containerId)) continue;
            if (depth >= 8)
            {
                Debug.LogWarning("递归渲染超过 8 层，" + cb.containerId + " 往下不再画");
                continue;
            }
            //递归调用渲染容器箱子（子树会动 -> 动态层）
            Space inner = state.spaces[cb.containerId];
            float innerScale = tileScale / Mathf.Max(inner.width, inner.height);
            BuildSpace(state, inner, sv.root, CellLocal(space, cb.position, tileScale), innerScale, depth + 1, isRecursionCopy, true);
        }
        //递归箱子渲染
        //副本里有递归箱格子就套娃，达到深度上限就不再画
        if (space.recursionBox != null && depth < MaxRecursionDepth)
        {
            float copyScale = tileScale / Mathf.Max(space.width, space.height);//正方形奇数边长，宽=高
            sv.recursionContentRoot = BuildSpace(state, space, sv.root, CellLocal(space, space.recursionBox.Value, tileScale), copyScale, depth + 1, true, true);//递归副本树会动 -> 动态层
        }
        //容器箱/递归箱子树的"目标达成"边框：动态生成 Outline 预制体挂在本子树 root 上（外观=内部内容，
        //没有自己的 outLine 子物体，边框要现挂）。缩放=子树整幅(=父图一格)再乘预制体自带的 1.05；
        //层级不在这里设置：直接用预制体自带的（DynamicLayer/100，镂空环画最上层也不遮挡内容）
        if (dynamicTree && outlinePrefab != null)
        {
            GameObject ol = UnityEngine.Object.Instantiate(outlinePrefab, rootGo.transform);
            ol.transform.localPosition = Vector3.zero;
            //在预制体自带缩放(1.05，框比格子大一圈)的基础上乘"子树整幅=父图一格"的大小
            ol.transform.localScale = ol.transform.localScale * (tileScale * Mathf.Max(space.width, space.height));
            ol.SetActive(false);
            sv.outlineObj = ol;
        }
        return rootGo.transform;
    }

    #endregion

    #region 每步同步（动态物体跟上逻辑数据）
    //同步所有空间的动态物体；forceSpaces 里的空间强制重摆箱子（被跨空间移动影响到）
    //stepDuration：本步移动的统一时长（0=各物体用默认时长），跨空间步要和幽灵箱同步节奏
    public void SyncAll(GameState state, HashSet<string> forceSpaces, float stepDuration)
    {
        foreach (SpaceView sv in spaceViews.Values)
        {
            SyncSpace(sv, forceSpaces != null && forceSpaces.Contains(sv.space.spaceId), stepDuration);
        }
        //递归箱的每层副本用同一份空间数据同步：主地图里的箱子动，各层副本里也跟着动
        for (int i = 0; i < recursionLayers.Count; i++)
        {
            SyncSpace(recursionLayers[i], forceSpaces != null && forceSpaces.Contains(recursionLayers[i].space.spaceId), stepDuration);
        }
        //目标格(N/U)显隐同步：被实体压住的目标格直接隐藏，彻底避免它与压上来的实体之间的渲染重叠
        UpdateNeedTargets(state);
        //容器箱/递归箱压上 N 时显示边框（挂在子树 root 上的 Outline 实例）
        SyncOutlineStates();
    }

    //容器箱/递归箱的边框显隐：所在格是 N(NeedBox) 就显示子树 root 上的 outlineObj（与普通箱子/玩家站上目标点的提示一致）
    //判定的空间数据、渲染视图分开遍历：容器子树视图在 spaceViews 里按容器ID取；递归副本树视图按 root 匹配在 recursionLayers 里找
    private void SyncOutlineStates()
    {
        //容器箱：子树视图=spaceViews[容器ID]，它压在哪个格由父空间的 containerBoxList 决定
        foreach (SpaceView sv in spaceViews.Values)
        {
            for (int i = 0; i < sv.space.containerBoxList.Count; i++)
            {
                ContainerBox cb = sv.space.containerBoxList[i];
                if (spaceViews.ContainsKey(cb.containerId) && spaceViews[cb.containerId].outlineObj != null)
                {
                    bool on = MapTileDic.GetTileType(sv.space.oneMap[cb.position.x][cb.position.y]) == TileType.NeedBox;
                    spaceViews[cb.containerId].outlineObj.SetActive(on);
                }
            }
        }
        //递归箱：每个有副本树的视图（主视图+所有副本层）——副本树 root 对应的子视图开边框
        for (int i = 0; i < recursionLayers.Count; i++) SyncRecursionOutline(recursionLayers[i]);
        foreach (SpaceView sv in spaceViews.Values) SyncRecursionOutline(sv);
    }

    //单个视图的递归箱边框开关：副本树视图(recursionContentRoot 对应的子视图)的 outline 跟着 D 位置走
    private void SyncRecursionOutline(SpaceView sv)
    {
        if (sv.recursionContentRoot == null || sv.space.recursionBox == null) return;
        SpaceView childSv = FindLayerByRoot(sv.recursionContentRoot);
        if (childSv == null || childSv.outlineObj == null) return;
        Vector2Int rb = sv.space.recursionBox.Value;
        childSv.outlineObj.SetActive(MapTileDic.GetTileType(sv.space.oneMap[rb.x][rb.y]) == TileType.NeedBox);
    }

    //按 root 找递归副本层视图（副本树视图的 root 匹配；每层最多 7 层，线性找足够）
    private SpaceView FindLayerByRoot(Transform root)
    {
        for (int i = 0; i < recursionLayers.Count; i++)
        {
            if (recursionLayers[i].root == root) return recursionLayers[i];
        }
        return null;
    }

    //目标格(N/U)显隐：格上有实体(箱子/容器/递归箱/玩家)就隐藏目标格预制体，空了就恢复显示。
    //规则与 GameController.HasEntityOn（胜利判定）完全一致：任意实体都算占位
    private void UpdateNeedTargets(GameState state)
    {
        if (state == null) return;
        foreach (SpaceView sv in spaceViews.Values) UpdateNeedTargetsInView(state, sv);
        for (int i = 0; i < recursionLayers.Count; i++) UpdateNeedTargetsInView(state, recursionLayers[i]);
    }

    private void UpdateNeedTargetsInView(GameState state, SpaceView sv)
    {
        foreach (KeyValuePair<Vector2Int, GameObject> kv in sv.needObjs)
        {
            bool occupied = HasEntityOn(state, sv.space, kv.Key);
            if (kv.Value != null && kv.Value.activeSelf == occupied) kv.Value.SetActive(!occupied);
        }
    }

    //某个格子上是否站着任意实体（普通箱子/容器箱子/递归箱子/玩家）
    private bool HasEntityOn(GameState state, Space space, Vector2Int pos)
    {
        if (space.boxPositions.Contains(pos)) return true;
        if (space.GetContainerBox(pos) != null) return true;
        if (space.recursionBox != null && space.recursionBox == pos) return true;
        //玩家只有一个：只可能压住他当前所在空间里的格子
        return state.CurrentSpace.spaceId == space.spaceId && space.playerPos == pos;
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
                ApplySorting(obj, DynamicLayerName, 10 + sv.depth);//重摆的箱子也遵守层级规则（与 BuildSpace 一致）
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
        //迷你玩家：跟着 playerPos 走（重摆=和箱子一样瞬移，常态=按步长滑动），站上 NeedPlayer 显示边框
        if (sv.playerObj != null)
        {
            Vector3 pTarget = CellLocal(sp, sp.playerPos, sv.tileScale);
            if (forceRebuild) sv.playerObj.transform.localPosition = pTarget;
            else sv.playerObj.GetComponent<MoveBox>().MoveTo(pTarget, stepDuration);
            SetOutlineActive(sv.playerObj, MapTileDic.GetTileType(sp.oneMap[sp.playerPos.x][sp.playerPos.y]) == TileType.NeedPlayer);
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
        //递归箱子：它的"外观"是本地图的整棵副本树，位置跟着 space.recursionBox 走
        if (sp.recursionBox != null && sv.recursionContentRoot != null)
        {
            sv.recursionContentRoot.GetComponent<MoveBox>().MoveTo(CellLocal(sp, sp.recursionBox.Value, sv.tileScale), stepDuration);
        }
    }
    #endregion

    #region 坐标换算（格 ↔ 局部/世界坐标）
    //某格在空间根下的局部坐标。两次换算：
    //① 轴翻转：逻辑坐标里 x=行(向下增大)、y=列(向右增大)；Unity 里 x 向右、y 向上——列进 x、行取反进 y
    //② 原点在中间：减 (边长-1)/2，让整张地图的中心落在原点（而不是 (0,0) 格在原点）
    private Vector3 CellLocal(Space space, Vector2Int logicPos, float tileScale)
    {
        float x = (logicPos.y - (space.width - 1) / 2f) * tileScale;
        float y = ((space.height - 1) / 2f - logicPos.x) * tileScale;
        return new Vector3(x, y, 0);
    }

    //某空间某格当前的"世界坐标"（考虑整棵树此刻的缩放，转场中每帧算也准确）
    public Vector3 CellWorld(Space space, Vector2Int cell)
    {
        if (space == null || !spaceViews.ContainsKey(space.spaceId)) return Vector3.zero;//安全考虑？
        SpaceView sv = spaceViews[space.spaceId];
        return sv.root.TransformPoint(CellLocal(space, cell, sv.tileScale));
    }

    //某空间一格当前的"世界大小"
    public float CellWorldScale(Space space)
    {
        if (space == null || !spaceViews.ContainsKey(space.spaceId)) return 1f;//安全考虑
        SpaceView sv = spaceViews[space.spaceId];
        return sv.root.lossyScale.x * sv.tileScale;
    }

    //世界坐标换算成某个视图层（主视图或某层副本）的格子，越界返回 false
    private bool TryWorldToCell(SpaceView sv, Vector3 worldPoint, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        Vector3 local = sv.root.InverseTransformPoint(worldPoint);//世界坐标转本地坐标
        //通过坐标算出行和列
        int col = Mathf.RoundToInt(local.x / sv.tileScale + (sv.space.width - 1) / 2f);
        int row = Mathf.RoundToInt((sv.space.height - 1) / 2f - local.y / sv.tileScale);
        if (row < 0 || row >= sv.space.height || col < 0 || col >= sv.space.width) return false;
        cell = new Vector2Int(row, col);
        return true;
    }

    //当前视角第 depth 层对应的视图（0=主视图，k=第k层副本；没有副本时退回主视图）
    private SpaceView ViewAtDepth(int depth)
    {
        if (depth > 0 && recursionLayers.Count >= depth) return recursionLayers[depth - 1];
        return spaceViews.ContainsKey("MainWorld") ? spaceViews["MainWorld"] : null;
    }

    //钻进递归箱第 depth 层看到的地图上，某格此刻的世界坐标（0=主视图）
    public Vector3 RecursionCellWorld(int depth, Vector2Int cell)
    {
        SpaceView sv = ViewAtDepth(depth);
        if (sv == null) return Vector3.zero;
        return sv.root.TransformPoint(CellLocal(sv.space, cell, sv.tileScale));
    }

    //钻进递归箱第 depth 层里一格此刻的世界大小（0=主视图）
    public float RecursionCellScale(int depth)
    {
        SpaceView sv = ViewAtDepth(depth);
        return sv == null ? 1f : sv.root.lossyScale.x * sv.tileScale;
    }

    //递归箱副本层数
    public int RecursionLayerCount
    {
        get { return recursionLayers.Count; }
    }

    //前 depth 层副本根的局部坐标逐层累加 = 第 depth 层地图中心此刻在树根坐标系里的实时位置
    //（读的是渲染树的实时坐标：递归箱被推动的滑动过程中，镜头跟踪用它才能贴住画面不脱轨）
    public Vector3 RecursionLayerCenter(int depth)
    {
        Vector3 sum = Vector3.zero;
        int n = Mathf.Min(depth, recursionLayers.Count);
        for (int i = 0; i < n; i++) sum += recursionLayers[i].root.localPosition;
        return sum;
    }

    #endregion

    #region 查询与拾取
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
        if (focusSpace == null || !spaceViews.ContainsKey(focusSpace.spaceId)) return null;//安全性判断
        if (!TryWorldToCell(spaceViews[focusSpace.spaceId], worldPoint, out Vector2Int cell)) return null;
        ContainerBox cb = focusSpace.GetContainerBox(cell);
        if (cb == null || !spaceViews.ContainsKey(cb.containerId)) return null;//安全性判断
        return cb;
    }

    //当前视角钻进递归箱第 recursionDepth 层时看到的地图上，worldPoint 处的小递归箱子：
    //返回它整棵副本树的根（悬停闪烁的目标）；没点到返回 null
    //（必须按"当前看到的那层"换算格子：点的是可见地图里的小递归箱，不能按根视图换算）
    public Transform GetRecursionBoxView(Space focusSpace, int recursionDepth, Vector3 worldPoint)
    {
        if (focusSpace == null || focusSpace.recursionBox == null) return null;
        SpaceView sv = ViewAtDepth(recursionDepth);
        if (sv == null) return null;
        if (!TryWorldToCell(sv, worldPoint, out Vector2Int cell)) return null;
        return focusSpace.recursionBox == cell ? sv.recursionContentRoot : null;
    }

    //当前视角下 worldPoint 处是不是递归箱子的格子（左键"假聚焦"判定用）
    public bool PickRecursionBox(Space focusSpace, int recursionDepth, Vector3 worldPoint)
    {
        return GetRecursionBoxView(focusSpace, recursionDepth, worldPoint) != null;
    }

    #endregion

    #region 传送动画配合（传送期间隐藏常规实体，播完直接落位）
    //显示/隐藏所有副本层的迷你玩家
    public void SetMiniPlayersActive(bool active)
    {
        for (int i = 0; i < recursionLayers.Count; i++)
        {
            if (recursionLayers[i].playerObj != null) recursionLayers[i].playerObj.SetActive(active);
        }
    }

    //传送动画结束时：把迷你玩家直接摆到当前逻辑位置并恢复显示
    //（隐藏期间 MoveBox 的滑动被冻结了——续播会从旧位置滑过来，必须跳过直接落位）
    public void SnapMiniPlayers()
    {
        for (int i = 0; i < recursionLayers.Count; i++)
        {
            SpaceView sv = recursionLayers[i];
            if (sv.playerObj == null) continue;
            Vector3 target = CellLocal(sv.space, sv.space.playerPos, sv.tileScale);
            sv.playerObj.transform.localPosition = target;
            sv.playerObj.GetComponent<MoveBox>().MoveTo(target, 0f);//起=终，取消挂起的滑动
            sv.playerObj.SetActive(true);
        }
    }
    //---- 箱子版（按格找实体，主视图+所有副本层） ----

    //显示/隐藏 "某格上的箱子"在所有层（主视图+副本）的实体
    public void SetBoxesActiveAt(Vector2Int cell, bool active)
    {
        for (int i = 0; i < recursionLayers.Count; i++) SetBoxActiveInView(recursionLayers[i], cell, active);
        if (spaceViews.ContainsKey("MainWorld")) SetBoxActiveInView(spaceViews["MainWorld"], cell, active);
    }
    
    //在某一层视图里开关"该格上的箱子"实体（操作的是普通箱子；这层没这个格就不动）
    private void SetBoxActiveInView(SpaceView sv, Vector2Int cell, bool active)
    {
        if (sv == null) return;
        int idx = sv.space.boxPositions.IndexOf(cell);
        if (idx >= 0 && idx < sv.boxObjs.Count && sv.boxObjs[idx] != null) sv.boxObjs[idx].SetActive(active);
    }

    //箱子的位置转换（递归模式）

    //箱子传送动画结束时：把"某格上的箱子"直接摆到当前逻辑位置并显示
    public void SnapBoxesAt(Vector2Int cell)
    {
        for (int i = 0; i < recursionLayers.Count; i++) SnapBoxInView(recursionLayers[i], cell);
        if (spaceViews.ContainsKey("MainWorld")) SnapBoxInView(spaceViews["MainWorld"], cell);
    }

    //在某一层视图里把"该格上的箱子"直接摆到逻辑位置并显示（隐藏期间 MoveBox 的滑动被冻结了，
    //恢复显示必须跳过挂起的滑动直接落位，否则它会从旧位置续播滑动穿帮）
    private void SnapBoxInView(SpaceView sv, Vector2Int cell)
    {
        if (sv == null) return;
        int idx = sv.space.boxPositions.IndexOf(cell);
        if (idx >= 0 && idx < sv.boxObjs.Count && sv.boxObjs[idx] != null)
        {
            GameObject obj = sv.boxObjs[idx];
            Vector3 target = CellLocal(sv.space, cell, sv.tileScale);
            obj.transform.localPosition = target;
            obj.GetComponent<MoveBox>().MoveTo(target, 0f);//起=终，取消挂起的滑动
            obj.SetActive(true);
        }
    }
    #endregion

    #region 外观辅助（目标点边框/空间配色）
    //开关物体上的 outLine 边框子物体（箱子/玩家站上目标点时显示）
    public void SetOutlineActive(GameObject obj, bool on)
    {
        Transform outline = obj.transform.Find("outLine");
        if (outline == null) return;
        if (outline.gameObject.activeSelf != on) outline.gameObject.SetActive(on);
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
    #endregion
}
