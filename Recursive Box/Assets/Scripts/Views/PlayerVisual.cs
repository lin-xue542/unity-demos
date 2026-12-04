using UnityEngine;

/// <summary>
/// 玩家实体视觉：全局唯一，挂在视图根下按"世界坐标"渲染。
/// 跨空间不删除不重建，起点格/终点格的世界坐标每帧重算，镜头转场缩放中也能贴着地图滑
/// </summary>
public class PlayerVisual
{
    #region 字段与构造
    private readonly GameObject playerPrefab;
    private readonly SceneTree tree;
    private readonly Transform parent;//玩家实体的父节点（视图根，不进场景树，不受镜头缩放影响）
    private readonly float crossDuration;//跨空间穿梭时长（和镜头转场同步）
    private GameObject playerObj;//玩家实体
    private MoveBox playerMoveBox;//实体上的 MoveBox（滑动由本类自己插值不靠它；保留引用只为读 moveDuration 当默认时长）
    private string fromSpaceId = "";//本次滑动的起点空间
    private Vector2Int fromCell;//本次滑动的起点格
    private string toSpaceId = "";//终点空间（=玩家当前逻辑空间）
    private Vector2Int toCell;//终点格
    private float timer;
    private float duration = 0.15f;
    private bool moving;
    public bool longMove;//是否处于 0.5 秒转场滑动
    private ParticleSystem trail;//移动拖尾（玩家实体下的子粒子，见"移动拖尾"region）

    public PlayerVisual(GameObject playerPrefab, SceneTree tree, Transform parent, float crossDuration)
    {
        this.playerPrefab = playerPrefab;
        this.tree = tree;
        this.parent = parent;
        this.crossDuration = crossDuration;
    }
    #endregion

    #region 锚定（不出滑动的直接摆位：开局初始化/传送瞬间）
    //初始化（InitMap时调用）
    public void EnsureCreated(GameState state)
    {
        if (playerObj != null) return;
        playerObj = UnityEngine.Object.Instantiate(playerPrefab, parent);
        SceneTree.ApplySorting(playerObj, SceneTree.DynamicLayerName, SceneTree.PlayerOrder);//全局玩家实体：动态层、比普通箱子(10+depth)恒高
        playerMoveBox = playerObj.GetComponent<MoveBox>();
        fromSpaceId = toSpaceId = state.CurrentSpace.spaceId;
        fromCell = toCell = state.CurrentSpace.playerPos;
        timer = 0f;
        moving = false;
        playerObj.transform.position = tree.CellWorld(state.CurrentSpace, state.CurrentSpace.playerPos);
        playerObj.transform.localScale = Vector3.one * tree.CellWorldScale(state.CurrentSpace);
        BuildTrail();//玩家实体只创建一次，拖尾也只建一次（之后换关复用）
    }

    //瞬移锚定到当前逻辑位置(递归模式需要）
    public void SnapTo(GameState state)
    {
        if (playerObj == null || state == null) return;
        Space cur = state.CurrentSpace;
        fromSpaceId = toSpaceId = cur.spaceId;
        fromCell = toCell = cur.playerPos;
        moving = false;
        longMove = false;//瞬移锚定=没有任何滑动在播，两个标记一起清（防 IsTransiting 卡真）
        playerObj.transform.position = tree.CellWorld(cur, cur.playerPos);
        playerObj.transform.localScale = Vector3.one * tree.CellWorldScale(cur);
    }
    #endregion

    #region 移动拖尾（滑动时撒小碎块，静止停发、余晖自然消散）
    //拖尾粒子系统挂在玩家实体下，但 simulationSpace=World：粒子出生在世界坐标后不跟着玩家走——留在身后才是"拖尾"
    private void BuildTrail()
    {
        GameObject go = new GameObject("MoveTrail");
        go.transform.SetParent(playerObj.transform, false);
        trail = go.AddComponent<ParticleSystem>();
        var main = trail.main;
        main.loop = true;
        main.playOnAwake = false;//由 Tick 按滑动状态手动控制发射
        main.startLifetime = 0.45f;
        main.startSpeed = 0f;//原地淡出，不乱飘
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);//格子的 12%~26%，小碎块
        main.maxParticles = 60;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        //颜色：跟玩家本体同色系（本体色~本体色提亮两档之间随机），透明度由 colorOverLifetime 渐隐
        Color baseCol = Color.white;
        SpriteRenderer sr = playerObj.GetComponent<SpriteRenderer>();
        if (sr != null) baseCol = sr.color;
        Color light = Color.Lerp(baseCol, Color.white, 0.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(baseCol, light);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);//出生随机朝向：碎屑散落感
        var emission = trail.emission;
        emission.rateOverTime = 22f;//0.15 秒一步 → 每步约 3 粒
        //颜色渐隐：alpha 0.9→0（与 startColor 相乘）
        var col = trail.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(grad);
        //尺寸收缩：碎块越飘越小
        var size = trail.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
        //渲染：借玩家本体贴图 + 内置 Sprites/Default 着色器（零外部资产依赖，挪资源目录也不受影响）
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default"));
        if (sr != null && sr.sprite != null) r.material.mainTexture = sr.sprite.texture;
        r.sortingLayerName = SceneTree.DynamicLayerName;
        r.sortingOrder = SceneTree.PlayerOrder - 1;//玩家(20)脚下、普通箱子(10+depth)之上
    }
    #endregion

    //每帧调用：检测逻辑位置变化 → 起滑/重新锚定；站上 NeedPlayer 目标点 → 显示边框
    //stepDuration：本步移动的统一时长（0=本步没有跨空间箱子，用默认规则）
    public void Tick(GameState state, float stepDuration)
    {
        if (playerObj == null || state == null) return;
        Space cur = state.CurrentSpace;
        if (cur.spaceId != toSpaceId || cur.playerPos != toCell)//如果玩家位置有所改变
        {
            bool crossSpace = cur.spaceId != toSpaceId;//判断是否跨越空间
            fromSpaceId = toSpaceId;
            fromCell = toCell;
            toSpaceId = cur.spaceId;
            toCell = cur.playerPos;
            timer = 0f;
            //跨空间穿梭和镜头转场同步（0.5 秒）；同空间但本步有箱子跨空间时，
            //也统一用本步时长（否则玩家 0.15 秒就走完，会追上 0.5 秒的幽灵箱造成穿模）
            if (crossSpace) duration = crossDuration;//跨空间：和镜头转场同步，用 0.5 秒
            else
            {
                //同空间：优先用本步统一时长（有跨空间箱/传送时=0.5 秒），没有则用脚本默认 0.15 秒
                float temp = stepDuration > 0f ? stepDuration : (playerMoveBox != null ? playerMoveBox.moveDuration : 0.15f);
                duration = Mathf.Max(temp, 0.0001f);//防止值太小
            }
            moving = true;
            longMove = crossSpace || stepDuration > 0f;//这 0.5 秒里"还有跨空间动画在播"（自己在穿梭或有幽灵箱/替身在飞），IsTransiting 据此闸住键盘
        }
        //站上 NeedPlayer 目标点 → 显示边框
        tree.SetOutlineActive(playerObj, MapTileDic.GetTileType(cur.oneMap[cur.playerPos.x][cur.playerPos.y]) == TileType.NeedPlayer);
        //拖尾：滑动中持续发射、静止停发（已发射的粒子继续存活渐隐，形成消散的余晖）
        if (trail != null)
        {
            if (moving && !trail.isEmitting) trail.Play();
            else if (!moving && trail.isEmitting) trail.Stop();
        }
        if (!moving)//非移动状态时，校准位置
        {
            //每帧重新锚定：镜头缩放/树重建时，格子的世界坐标会变
            playerObj.transform.position = tree.CellWorld(cur, cur.playerPos);
            playerObj.transform.localScale = Vector3.one * tree.CellWorldScale(cur);
            return;
        }
        //移动状态时，更新移动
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
