using UnityEngine;

/// <summary>
/// 玩家实体视觉：全局唯一，挂在视图根下按"世界坐标"渲染。
/// 跨空间不删除不重建，只在起点格和终点格之间平滑滑动（丝滑穿梭）。
/// 起点格/终点格的世界坐标每帧重算，所以镜头转场缩放中也能贴着地图滑。
/// </summary>
public class PlayerVisual
{
    private readonly GameObject playerPrefab;
    private readonly SceneTree tree;
    private readonly Transform parent;//玩家实体的父节点（视图根，不进场景树，不受镜头缩放影响）
    private readonly float crossDuration;//跨空间穿梭时长（和镜头转场同步）
    private GameObject playerObj;
    private MoveBox playerMoveBox;
    private string fromSpaceId = "";//本次滑动的起点空间
    private Vector2Int fromCell;//本次滑动的起点格
    private string toSpaceId = "";//终点空间（=玩家当前逻辑空间）
    private Vector2Int toCell;//终点格
    private float timer;
    private float duration = 0.15f;
    private bool moving;
    private bool longMove;//本步是否 0.5 秒转场滑动（玩家跨空间，或本步有箱子跨空间）

    public PlayerVisual(GameObject playerPrefab, SceneTree tree, Transform parent, float crossDuration)
    {
        this.playerPrefab = playerPrefab;
        this.tree = tree;
        this.parent = parent;
        this.crossDuration = crossDuration;
    }

    //初始化（InitMap 时调用一次）
    public void EnsureCreated(GameState state)
    {
        if (playerObj != null) return;
        playerObj = UnityEngine.Object.Instantiate(playerPrefab, parent);
        playerMoveBox = playerObj.GetComponent<MoveBox>();
        fromSpaceId = toSpaceId = state.CurrentSpaceId;
        fromCell = toCell = state.CurrentSpace.playerPos;
        timer = 0f;
        moving = false;
        playerObj.transform.position = tree.CellWorld(state.CurrentSpace, state.CurrentSpace.playerPos);
        playerObj.transform.localScale = Vector3.one * tree.CellWorldScale(state.CurrentSpace);
    }

    //0.5 秒转场滑动是否还在播放（GameView 转发给控制器，转场期间不接受键盘监听）
    public bool IsTransiting
    {
        get { return moving && longMove; }
    }

    //每帧调用：检测逻辑位置变化 → 起滑/重新锚定；站上 NeedPlayer 目标点 → 显示边框
    //stepDuration：本步移动的统一时长（0=本步没有跨空间箱子，用默认规则）
    public void Tick(GameState state, float stepDuration)
    {
        if (playerObj == null || state == null) return;
        Space cur = state.CurrentSpace;
        if (cur.spaceId != toSpaceId || cur.playerPos != toCell)
        {
            bool crossSpace = cur.spaceId != toSpaceId;
            fromSpaceId = toSpaceId;
            fromCell = toCell;
            toSpaceId = cur.spaceId;
            toCell = cur.playerPos;
            timer = 0f;
            //跨空间穿梭和镜头转场同步（0.5 秒）；同空间但本步有箱子跨空间时，
            //也统一用本步时长（否则玩家 0.15 秒就走完，会追上 0.5 秒的幽灵箱造成穿模）
            duration = crossSpace ? crossDuration
                : Mathf.Max(stepDuration > 0f ? stepDuration : (playerMoveBox != null ? playerMoveBox.moveDuration : 0.15f), 0.0001f);
            moving = true;
            longMove = crossSpace || stepDuration > 0f;//两种情况都是 0.5 秒转场滑动
        }
        //站上 NeedPlayer 目标点 → 显示边框
        tree.SetOutlineActive(playerObj, MapTileDic.GetTileType(cur.oneMap[cur.playerPos.x][cur.playerPos.y]) == TileType.NeedPlayer);
        if (!moving)
        {
            //闲着也要每帧重新锚定：镜头缩放/整树重建时，格子的世界坐标会变
            playerObj.transform.position = tree.CellWorld(cur, cur.playerPos);
            playerObj.transform.localScale = Vector3.one * tree.CellWorldScale(cur);
            return;
        }
        timer += Time.deltaTime;
        float k = Mathf.Clamp01(timer / Mathf.Max(duration, 0.0001f));
        Vector3 fromPos = tree.CellWorld(state.spaces[fromSpaceId], fromCell);
        Vector3 toPos = tree.CellWorld(cur, toCell);
        float fromScale = tree.CellWorldScale(state.spaces[fromSpaceId]);
        float toScale = tree.CellWorldScale(cur);
        playerObj.transform.position = Vector3.Lerp(fromPos, toPos, k);
        playerObj.transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, k);
        if (k >= 1f) { moving = false; longMove = false; }
    }
}
