using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 视图编排层：初始化各视图服务并路由每帧更新。
/// 场景树=SceneTree（构建/同步/拾取/世界坐标换算/配色），
/// 箱子穿梭=BoxShuttle（跨空间幽灵动画），玩家实体=PlayerVisual，悬停闪烁=HoverBlink。
/// 本类只保留：聚焦深度游标（viewFocusId：左键进一层、右键退一层）、镜头缩放转场、鼠标事件路由、
/// 递归箱视角（常驻第3层 + 左/右键"假聚焦"弹回的自相似幻象 + 镜头贴塔跟踪）。
/// </summary>
public class GameView : MonoBehaviour
{
    #region 视图服务（Awake 构造的 5 个纯 C# 类，由本类统一驱动）
    private SceneTree tree;
    private BoxShuttle boxShuttle;
    private PlayerVisual playerVisual;
    private HoverBlink hoverBlink;
    private TeleportFX teleportFx;
    #endregion

    #region 状态字段（视角/转场/统一步长）
    private GameState cachedState;//当前逻辑状态（每步从控制器同步）
    private string viewFocusId = "";//当前视角聚焦的空间（深度游标）
    private string lastPlayerSpaceId = "";//玩家上次所在空间（视角跟随用）
    private float stepDuration;//本步移动的统一时长（0=各物体用默认时长），UpdateVisuals 决定、每帧 Tick 消费
    private int viewRecursionDepth;//当前视角钻进递归箱的层数（0=没在递归箱里）
    private Coroutine viewTween;//正在播放的镜头转场
    private Coroutine recursionFakeFocus;//正在播放的递归箱"假聚焦"（推近/拉远后瞬间弹回的幻象）
    private Coroutine teleportAnim;//正在播放的边界传送动画（走出递归地图）
    private const float ViewTweenDuration = 0.5f;//镜头转场时长（玩家跨空间穿梭同长）
    private const int RecursionHomeDepth = 2;//递归箱关卡镜头常驻深度：对着第2层副本（主视图算第1层的话就是"第3层"）
    #endregion

    #region 初始化与每步同步（控制器调用）
    //开局装配一次：加载预制体，构造 5 个纯 C# 视图服务（它们不是 MonoBehaviour、没有自己的 Update，全靠本类每帧驱动）
    //放 Awake 而不是 Start：Unity 先跑完全部对象的 Awake 才跑 Start——GameController.Start 一上来
    //就要调 InitMap 用 tree 和 playerVisual，必须保证它们此刻已经构造完毕
    private void Awake()
    {
        GameObject playerPrefab = Resources.Load<GameObject>("Prefabs/Box/Player");
        GameObject puBoxPrefab = Resources.Load<GameObject>("Prefabs/Box/PuBox");
        GameObject wallPrefab = Resources.Load<GameObject>("Prefabs/Terrain/Wall");
        GameObject needBoxPrefab = Resources.Load<GameObject>("Prefabs/Terrain/NeedBox");
        GameObject needPlayerPrefab = Resources.Load<GameObject>("Prefabs/Terrain/NeedPlayer");
        GameObject outlinePrefab = Resources.Load<GameObject>("Prefabs/Terrain/outLine");//容器/递归箱压上 N 时的边框
        tree = new SceneTree(transform, puBoxPrefab, wallPrefab, needBoxPrefab, needPlayerPrefab, playerPrefab, outlinePrefab);
        boxShuttle = new BoxShuttle(transform, puBoxPrefab, tree, ViewTweenDuration);
        playerVisual = new PlayerVisual(playerPrefab, tree, transform, ViewTweenDuration);
        hoverBlink = new HoverBlink(tree);
        teleportFx = new TeleportFX(transform, playerPrefab, puBoxPrefab, tree, ViewTweenDuration);
        //帧更新统一交给 MonoMgr：Awake 注册、OnDestroy 注销（MonoMgr 过场景保留，不注销会悬空引用）
        MonoMgr.Instance.AddUpdateListener(UpdateDrive);
        MonoMgr.Instance.AddLateUpdateListener(LateUpdateDrive);
    }

    private void OnDestroy()
    {
        //场景关闭时 MonoMgr 可能已先被销毁（Instance 返回 null）：判空后再注销，
        //避免在关闭过程中触发单例重建（Unity 会报 "Some objects were not cleaned up when closing the scene"）
        MonoMgr mono = MonoMgr.Instance;
        if (mono == null) return;
        mono.RemoveUpdateListener(UpdateDrive);
        mono.RemoveLateUpdateListener(LateUpdateDrive);
    }

    /// <summary>
    /// 初始场景渲染
    /// </summary>
    public void InitMap(GameState gameState)
    {
        cachedState = gameState;
        //重开/切关时视图可能残留"上一步的演出"：全部停掉再整图重建（首次开局时这些本来就没在跑，同样安全）
        StopAllCoroutines();//停镜头转场/假聚焦/传送动画
        viewTween = null;
        recursionFakeFocus = null;
        teleportAnim = null;//协程字段要手动清零，否则 IsTransiting 会永远卡在 true
        stepDuration = 0f;
        boxShuttle.Clear();//幽灵箱引用的实体箱子马上要被销毁重建，先清空
        teleportFx.Stop();//销毁飞行中的传送替身
        tree.BuildScene(gameState);//生成场景树(容器树/递归树)
        //环境粒子：按新关主地图尺寸把发射环贴到地图外圈（粒子只在地图矩形外出生，见 LevelParticlesFit）
        GameObject lpGo = GameObject.Find("LevelParticles");
        if (lpGo != null && gameState.spaces.ContainsKey("MainWorld"))
        {
            LevelParticlesFit particleFit = lpGo.GetComponent<LevelParticlesFit>();
            if (particleFit != null) particleFit.SetBounds(gameState.spaces["MainWorld"].width, gameState.spaces["MainWorld"].height);
        }
        playerVisual.EnsureCreated(gameState);//生成玩家（实体只创建一次，之后重开关卡复用）
        playerVisual.SnapTo(gameState);//玩家实体直接锚定新出生点（重开时它还停在上一关的位置，不锚定会从旧位置滑过来）
        lastPlayerSpaceId = gameState.CurrentSpace.spaceId;
        viewFocusId = gameState.CurrentSpace.spaceId;
        //如果是递归模式：镜头初始对着第3层地图（主地图 1 格=1 单位）
        int homeDepth = gameState.spaces["MainWorld"].recursionBox != null ? RecursionHomeDepth : 0;
        ApplyViewOf(viewFocusId, homeDepth, true);//直接摆好初始视角，不播转场
    }

    /// <summary>
    /// 每步操作后同步渲染：场景树同步 + 幽灵箱生成 + 玩家跨空间时视角跟随
    /// teleportStep：本步含递归箱传送（替身要飞 0.5 秒）
    /// </summary>
    public void UpdateVisuals(GameState state, List<MoveCommand.MoveInfo> crossMoves, bool teleportStep)
    {
        cachedState = state;
        //有容器的"所在空间"变了（比如被推进了另一个容器）→ 整棵树重建（罕见，简单处理）
        if (tree.AnyContainerChangedSpace())
        {
            tree.BuildScene(state);
            boxShuttle.Clear();
        }
        //受跨空间移动影响的空间，箱子列表强制重摆（数量没变时，旧物体和数据的对应关系会错位）？？？
        //记录所有移动数据
        HashSet<string> touched = new HashSet<string>();
        if (crossMoves != null)
        {
            for (int i = 0; i < crossMoves.Count; i++)
            {
                touched.Add(crossMoves[i].FromSpaceId);
                touched.Add(crossMoves[i].ToSpaceId);
            }
        }
        //本步有箱子跨空间或者有递归传送(运动时长0.5s)
        stepDuration = (crossMoves != null && crossMoves.Count > 0) || teleportStep ? ViewTweenDuration : 0f;
        tree.SyncAll(state, touched, stepDuration);
        boxShuttle.SpawnFromRecords(crossMoves);
        //玩家跨空间移动了 → 视角跟着走
        if (state.CurrentSpace.spaceId != lastPlayerSpaceId)
        {
            lastPlayerSpaceId = state.CurrentSpace.spaceId;
            viewFocusId = state.CurrentSpace.spaceId;
            ApplyViewOf(viewFocusId, 0, false);
        }
    }
    #endregion

    #region 每帧驱动与镜头贴塔（MonoMgr 驱动的 Update/LateUpdate）
    //每帧驱动 4 个服务，顺序固定：悬停闪烁 → 幽灵箱 → 玩家实体 → 传送替身（互不依赖，先后不影响结果）
    //cachedState 为空 = 控制器还没调 InitMap（未开局），这一帧直接跳过
    private void UpdateDrive()
    {
        if (cachedState == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        hoverBlink.Tick(mouseWorld, ResolveFocusSpace(), viewRecursionDepth);//悬停闪烁：容器优先，其次拾取递归箱
        boxShuttle.Tick(cachedState);
        playerVisual.Tick(cachedState, stepDuration);
        teleportFx.Tick();
    }

    //递归箱视角跟踪：钻在递归箱内层时，镜头每帧贴住当前那层地图的实时位置
    //放在 LateUpdate 时机：MoveBox 的推动滑动发生在 Update，
    //这里读到的坐标永远是本帧最新值——递归箱被推动的滑动过程中镜头也不落后一帧
    private void LateUpdateDrive()
    {
        if (cachedState == null) return;
        if (viewTween == null && recursionFakeFocus == null && viewRecursionDepth > 0) TrackRecursionView();
    }

    //瞬间聚焦正确的地图
    private void TrackRecursionView()
    {
        Space f = ResolveFocusSpace();
        if (f == null || f.recursionBox == null) return;
        //递归模式
        float scale = Mathf.Pow(Mathf.Max(f.width, f.height), viewRecursionDepth);
        Vector3 center = tree.RecursionLayerCenter(viewRecursionDepth);
        tree.Root.localScale = Vector3.one * scale;
        tree.Root.position = new Vector3(-center.x * scale, -center.y * scale, 0f);
    }
    #endregion

    //0.5 秒转场是否还在播放：玩家跨空间/跨空间步滑动、镜头转场（鼠标聚焦/假聚焦）或边界传送动画
    //控制器在转场期间不接受键盘监听（方向键/Z），防止连点中断转场或和镜头打架
    public bool IsTransiting
    {
        get { return playerVisual.longMove || viewTween != null || teleportAnim != null; }
    }


    #region 边界传送动画（递归模式：玩家/箱子走出/走进地图）
    //实体走出/走进地图边界的传送动画：
    //每层副本各派一个飞行替身同步演出
    //播完瞬间落位（逻辑位置早已更新，各层迷你实体接手渲染）
    public void PlayRecursionTeleport(bool isBox, bool isEnter, Vector2Int fromPos, Vector2Int toPos)
    {
        if (cachedState == null) return;
        if (teleportAnim != null) return;//上一段还在播（键盘有闸，理论上来不及）
        teleportAnim = StartCoroutine(TeleportAnim(isBox, isEnter, fromPos, toPos));
    }

    private IEnumerator TeleportAnim(bool isBox, bool isEnter, Vector2Int fromPos, Vector2Int toPos)
    {
        if (tree.RecursionLayerCount <= 0) { teleportAnim = null; yield break; }
        //传送期间对应实体的常规渲染先藏起来（防双重演出），播完由它们接手渲染落点
        if (isBox) tree.SetBoxesActiveAt(toPos, false);
        else
        {
            tree.SetMiniPlayersActive(false);
            playerVisual.SnapTo(cachedState);//玩家直接移动到目标位置，没有参与动画
        }
        teleportFx.Play(isBox, isEnter, fromPos, toPos);
        while (teleportFx.IsPlaying) yield return null;
        //跳过被冻结的滑动，直接落位显示（落点=对应替身的终点）
        if (isBox) tree.SnapBoxesAt(toPos);
        else tree.SnapMiniPlayers();
        teleportAnim = null;
    }
    #endregion

    #region 鼠标视角控制（左键进一层/右键退一层）

    #region 左键/右键输入入口
    //左键：视角进入当前地图里点中的那个容器箱子
    public bool TryFocusContainerUnderMouse()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        return FocusContainerAt(cam.ScreenToWorldPoint(Input.mousePosition));
    }

    //把视角推进"世界坐标 worldPoint 处的容器/递归箱子"（左键入口的内部实现，公开以便测试与扩展）
    public bool FocusContainerAt(Vector3 worldPoint)
    {
        ContainerBox cb = tree.PickContainer(ResolveFocusSpace(), worldPoint);
        if (cb != null)
        {
            viewFocusId = cb.containerId;
            ApplyViewOf(viewFocusId, 0, false);
            return true;
        }
        //点到的是递归箱子：像进容器一样把镜头往箱子里推近一层，播完的瞬间弹回原位
        if (tree.PickRecursionBox(ResolveFocusSpace(), viewRecursionDepth, worldPoint))
        {
            StartRecursionFakeFocus(RecursionHomeDepth + 1);
            return true;
        }
        return false;
    }



    //右键：视角退到上一层深度（主地图外面没有世界，不反应）
    public void FocusOutward()
    {
        if (cachedState == null || !cachedState.spaces.ContainsKey(viewFocusId)) return;
        Space f = cachedState.spaces[viewFocusId];
        //递归箱关卡：从第3层拉远回第2层，播完的瞬间弹回第3层（自相似，玩家看不出切换）
        if (f.recursionBox != null)
        {
            StartRecursionFakeFocus(RecursionHomeDepth - 1);//假聚焦
            return;
        }
        if (f.parentSpaceId == "NULL" || !cachedState.spaces.ContainsKey(f.parentSpaceId)) return;
        viewFocusId = f.parentSpaceId;
        ApplyViewOf(viewFocusId, 0, false);//容器视角转换
    }
    #endregion

    #region 假聚焦（推近/拉远后瞬间弹回的套娃幻象）
    //递归箱"假聚焦"：镜头向 targetDepth 播 0.5 秒转场（推近进箱/拉远出一层），
    //播完的瞬间把镜头瞬移回常驻的第3层——前后画面自相似，玩家看不出切换（无限套娃幻象）
    //转场期间 IsTransiting 为真（键盘被闸门挡住），连点会被忽略
    private void StartRecursionFakeFocus(int targetDepth)
    {
        if (cachedState == null) return;
        if (recursionFakeFocus != null) return;//上一段假聚焦还在播，忽略
        recursionFakeFocus = StartCoroutine(RecursionFakeFocus(targetDepth));
    }

    /// <summary>
    /// 负责视角转场+瞬间弹回（递归模式）
    /// </summary>
    /// <param name="targetDepth"></param>
    /// <returns></returns>
    private IEnumerator RecursionFakeFocus(int targetDepth)
    {
        ApplyViewOf(viewFocusId, targetDepth, false);
        while (viewTween != null) yield return null;//等转场播完（期间键盘不监听）
        ApplyViewOf(viewFocusId, RecursionHomeDepth, true);//瞬间弹回常驻视角
        recursionFakeFocus = null;
    }
    #endregion

    #region 镜头聚焦与转场（ApplyViewOf 体系）
    //镜头：聚焦某空间时整棵树的缩放/位置/相机视野，转场过去（instant=true 直接摆好）
    //recursionDepth：视角再往递归箱里钻的层数（0=正常聚焦这一层地图，>0=钻进箱中第几层）
    private void ApplyViewOf(string focusId, int recursionDepth, bool instant)
    {
        Camera cam = Camera.main;
        if (cam == null || cachedState == null || !cachedState.spaces.ContainsKey(focusId)) return;
        Space f = cachedState.spaces[focusId];
        //容器箱子的聚焦方案：从根出发找到对应空间，期间计算位置与缩放
        //沿链条从根走到聚焦空间：缩放=各层边长连乘，位置=聚焦空间中心在根坐标里的偏移
        List<string> chain = SpaceChainOf(focusId);
        float scale = 1f;
        float tile = 1f;
        Vector2 center = Vector2.zero;
        for (int i = 1; i < chain.Count; i++)
        {
            Space parentSpace = cachedState.spaces[chain[i - 1]];
            Space child = cachedState.spaces[chain[i]];
            ContainerBox cb = null;
            for (int j = 0; j < parentSpace.containerBoxList.Count; j++)
            {
                //找到容器箱子的具体位置
                if (parentSpace.containerBoxList[j].containerId == child.spaceId)
                {
                    cb = parentSpace.containerBoxList[j];
                    break;
                }
            }
            if (cb == null) break;//链条断了（不该发生），按已算到的层级处理
            //根据 容器箱子的信息 更新计算的 位置和缩放
            float cellMax = Mathf.Max(child.width, child.height);
            center += new Vector2(cb.position.y - (parentSpace.width - 1) / 2f, (parentSpace.height - 1) / 2f - cb.position.x) * tile;
            tile /= cellMax;
            scale *= cellMax;
        }
        //递归箱：根据递归层数计算位置缩放
        if (f.recursionBox != null)
        {
            float cellMax = Mathf.Max(f.width, f.height);
            Vector2 boxOffset = new Vector2(f.recursionBox.Value.y - (f.width - 1) / 2f, (f.height - 1) / 2f - f.recursionBox.Value.x);
            for (int i = 0; i < recursionDepth; i++)
            {
                center += boxOffset * tile;
                tile /= cellMax;
                scale *= cellMax;
            }
        }
        //同步更新聚焦深度
        viewRecursionDepth = f.recursionBox != null ? recursionDepth : 0;
        //相机视野：按聚焦地图的尺寸自适应（聚焦地图 1 格=1 单位）
        float halfH = f.height / 2f + 0.75f;
        float halfW = f.width / 2f + 0.75f;
        float ortho = Mathf.Max(halfH, halfW / cam.aspect);
        Vector3 targetScale = Vector3.one * scale;
        Vector3 targetPos = new Vector3(-center.x * scale, -center.y * scale, 0f);
        if (instant)
        {
            //如果是瞬间变化，直接赋值(更改的是整颗树的缩放和位置，而不是镜头)
            tree.Root.localScale = targetScale;
            tree.Root.position = targetPos;
            cam.orthographicSize = ortho;
            return;
        }
        //如果有别的镜头聚焦正在进行，先停止
        if (viewTween != null) StopCoroutine(viewTween);
        //开始聚焦
        viewTween = StartCoroutine(ViewTween(targetScale, targetPos, ortho));
    }

    //镜头转场协程：整棵树缩放/平移+相机视野一起缓动——真的放大缩小，父地图一直在
    private IEnumerator ViewTween(Vector3 targetScale, Vector3 targetPos, float targetOrtho)
    {
        Camera cam = Camera.main;
        Vector3 startScale = tree.Root.localScale;
        Vector3 startPos = tree.Root.position;
        float startOrtho = cam.orthographicSize;
        float time = 0f;
        while (time < ViewTweenDuration)
        {
            time += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, time / ViewTweenDuration);
            tree.Root.localScale = Vector3.Lerp(startScale, targetScale, k);
            tree.Root.position = Vector3.Lerp(startPos, targetPos, k);
            cam.orthographicSize = Mathf.Lerp(startOrtho, targetOrtho, k);
            yield return null;
        }
        tree.Root.localScale = targetScale;
        tree.Root.position = targetPos;
        cam.orthographicSize = targetOrtho;
        viewTween = null;
    }

    //从某空间沿父链走到根，返回 [根, ..., 某空间]
    private List<string> SpaceChainOf(string spaceId)
    {
        List<string> chain = new List<string>();
        string s = spaceId;
        while (cachedState != null && cachedState.spaces.ContainsKey(s))
        {
            chain.Insert(0, s);//在数组头插入空间
            Space sp = cachedState.spaces[s];
            //如果是主空间或者该空间数据中没有登记就退出
            if (sp.parentSpaceId == "NULL" || !cachedState.spaces.ContainsKey(sp.parentSpaceId)) break;
            s = sp.parentSpaceId;//找父空间
        }
        return chain;
    }
    #endregion

    //当前聚焦的空间（视角无效时返回 null）
    private Space ResolveFocusSpace()
    {
        return cachedState != null && cachedState.spaces.ContainsKey(viewFocusId) ? cachedState.spaces[viewFocusId] : null;
    }
    #endregion

}
