using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 视图编排层：初始化各视图服务并路由每帧更新。
/// 场景树=SceneTree（构建/同步/拾取/世界坐标换算/配色），
/// 箱子穿梭=BoxShuttle（跨空间幽灵动画），玩家实体=PlayerVisual，悬停闪烁=HoverBlink。
/// 本类只保留：聚焦深度游标（viewFocusId：左键进一层、右键退一层）、镜头缩放转场、鼠标事件路由。
/// </summary>
public class GameView : MonoBehaviour
{
    private SceneTree tree;
    private BoxShuttle boxShuttle;
    private PlayerVisual playerVisual;
    private HoverBlink hoverBlink;

    private GameState cachedState;//当前逻辑状态（每步从控制器同步）
    private string viewFocusId = "";//当前视角聚焦的空间（深度游标）
    private string lastPlayerSpaceId = "";//玩家上次所在空间（视角跟随用）
    private float stepDuration;//本步移动的统一时长（0=各物体用默认时长），UpdateVisuals 决定、每帧 Tick 消费
    private Coroutine viewTween;//正在播放的镜头转场
    private const float ViewTweenDuration = 0.5f;//镜头转场时长（玩家跨空间穿梭同长）

    private void Awake()
    {
        GameObject playerPrefab = Resources.Load<GameObject>("Prefabs/Player");
        GameObject puBoxPrefab = Resources.Load<GameObject>("Prefabs/PuBox");
        GameObject wallPrefab = Resources.Load<GameObject>("Prefabs/Wall");
        GameObject needBoxPrefab = Resources.Load<GameObject>("Prefabs/NeedBox");
        GameObject needPlayerPrefab = Resources.Load<GameObject>("Prefabs/NeedPlayer");

        tree = new SceneTree(transform, puBoxPrefab, wallPrefab, needBoxPrefab, needPlayerPrefab);
        boxShuttle = new BoxShuttle(transform, puBoxPrefab, tree, ViewTweenDuration);
        playerVisual = new PlayerVisual(playerPrefab, tree, transform, ViewTweenDuration);
        hoverBlink = new HoverBlink(tree);
    }

    /// <summary>
    /// 初始场景渲染
    /// </summary>
    public void InitMap(GameState gameState)
    {
        cachedState = gameState;
        tree.BuildScene(gameState);
        playerVisual.EnsureCreated(gameState);
        lastPlayerSpaceId = gameState.CurrentSpaceId;
        viewFocusId = gameState.CurrentSpaceId;
        ApplyViewOf(viewFocusId, true);//直接摆好初始视角，不播转场
    }

    /// <summary>
    /// 每步操作后同步渲染：场景树同步 + 幽灵箱生成 + 玩家跨空间时视角跟随
    /// </summary>
    public void UpdateVisuals(GameState state, List<MoveCommand.MoveInfo> crossMoves)
    {
        cachedState = state;
        //有容器的"所在空间"变了（比如被推进了另一个容器）→ 整棵树重建（罕见，简单处理）
        if (tree.AnyContainerChangedSpace())
        {
            tree.BuildScene(state);
            boxShuttle.Clear();
        }
        //受跨空间移动影响的空间，箱子列表强制重摆（数量没变时，旧物体和数据的对应关系会错位）
        HashSet<string> touched = new HashSet<string>();
        if (crossMoves != null)
        {
            for (int i = 0; i < crossMoves.Count; i++)
            {
                touched.Add(crossMoves[i].FromSpaceId);
                touched.Add(crossMoves[i].ToSpaceId);
            }
        }
        //本步有箱子跨空间（幽灵箱要滑 0.5 秒）→ 整步所有移动统一 0.5 秒：
        //否则同图的玩家/箱子 0.15 秒就走完，会追上还在半路的幽灵箱造成穿模
        stepDuration = crossMoves != null && crossMoves.Count > 0 ? ViewTweenDuration : 0f;
        tree.SyncAll(state, touched, stepDuration);
        boxShuttle.SpawnFromRecords(crossMoves);
        //玩家跨空间移动了 → 视角跟着走
        if (state.CurrentSpaceId != lastPlayerSpaceId)
        {
            lastPlayerSpaceId = state.CurrentSpaceId;
            viewFocusId = state.CurrentSpaceId;
            ApplyViewOf(viewFocusId, false);
        }
    }

    private void Update()
    {
        if (cachedState == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        hoverBlink.Tick(mouseWorld, ResolveFocusSpace());
        boxShuttle.Tick(cachedState);
        playerVisual.Tick(cachedState, stepDuration);
    }

    //玩家 0.5 秒转场滑动是否还在播放（玩家跨空间进入/退出，或本步有箱子跨空间）
    //控制器在转场期间不接受键盘监听（方向键/Z），防止连点中断转场动画
    public bool IsTransiting
    {
        get { return playerVisual.IsTransiting; }
    }

    //左键：视角进入当前地图里点中的那个容器箱子（只进一层）
    public bool TryFocusContainerUnderMouse()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        return FocusContainerAt(cam.ScreenToWorldPoint(Input.mousePosition));
    }

    //把视角推进"世界坐标 worldPoint 处的容器箱子"（左键入口的内部实现，公开以便测试与扩展）
    public bool FocusContainerAt(Vector3 worldPoint)
    {
        ContainerBox cb = tree.PickContainer(ResolveFocusSpace(), worldPoint);
        if (cb == null) return false;
        viewFocusId = cb.containerId;
        ApplyViewOf(viewFocusId, false);
        return true;
    }

    //右键：视角退到上一层深度（主地图外面没有世界，不反应）
    public void FocusOutward()
    {
        if (cachedState == null || !cachedState.spaces.ContainsKey(viewFocusId)) return;
        Space f = cachedState.spaces[viewFocusId];
        if (f.parentSpaceId == "NULL" || !cachedState.spaces.ContainsKey(f.parentSpaceId)) return;
        viewFocusId = f.parentSpaceId;
        ApplyViewOf(viewFocusId, false);
    }

    //当前聚焦的空间（视角无效时返回 null）
    private Space ResolveFocusSpace()
    {
        return cachedState != null && cachedState.spaces.ContainsKey(viewFocusId) ? cachedState.spaces[viewFocusId] : null;
    }

    //镜头：聚焦某空间时整棵树的缩放/位置/相机视野，转场过去（instant=true 直接摆好）
    private void ApplyViewOf(string focusId, bool instant)
    {
        Camera cam = Camera.main;
        if (cam == null || cachedState == null || !cachedState.spaces.ContainsKey(focusId)) return;
        Space f = cachedState.spaces[focusId];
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
                if (parentSpace.containerBoxList[j].containerId == child.spaceId)
                {
                    cb = parentSpace.containerBoxList[j];
                    break;
                }
            }
            if (cb == null) break;//链条断了（不应该发生），按已算到的层级处理
            float cellMax = Mathf.Max(child.width, child.height);
            center += new Vector2(cb.position.y - (parentSpace.width - 1) / 2f, (parentSpace.height - 1) / 2f - cb.position.x) * tile;
            tile /= cellMax;
            scale *= cellMax;
        }
        //相机视野：按聚焦地图的尺寸自适应（聚焦地图 1 格=1 单位）
        float halfH = f.height / 2f + 0.75f;
        float halfW = f.width / 2f + 0.75f;
        float ortho = Mathf.Max(halfH, halfW / cam.aspect);
        Vector3 targetScale = Vector3.one * scale;
        Vector3 targetPos = new Vector3(-center.x * scale, -center.y * scale, 0f);
        if (instant)
        {
            tree.Root.localScale = targetScale;
            tree.Root.position = targetPos;
            cam.orthographicSize = ortho;
            return;
        }
        if (viewTween != null) StopCoroutine(viewTween);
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
            chain.Insert(0, s);
            Space sp = cachedState.spaces[s];
            if (sp.parentSpaceId == "NULL" || !cachedState.spaces.ContainsKey(sp.parentSpaceId)) break;
            s = sp.parentSpaceId;
        }
        return chain;
    }
}
