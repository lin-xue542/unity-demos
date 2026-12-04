using System;
using System.Collections.Generic;
using UnityEngine;

public class GameController : MonoBehaviour
{
    #region 字段与初始化
    private GameState state;//数据
    private GameView view;//游戏渲染脚本
    private MoveEngine engine;//移动推导引擎：单步移动的所有规则
    private Stack<ICommand> commandHistory = new Stack<ICommand>();//指令栈
    private int currentLevelIndex;//当前关卡下标（0 起，选关用）

    //音效事件：控制器在关键节点发布（只管"发生了什么"），订阅方（AudioManager 等）自己决定怎么播
    //OnMoveFailed=失效移动（撞墙推不动；转场中被闸掉的按键不算，那不是玩家的有效尝试）
    //OnNormalMoved=普通移动成功（含推箱，本步没有任何实体跨越空间）
    //OnCrossSpaceMoved=本步有实体跨越空间（玩家进出容器、箱子推入/推出容器、递归传送）
    //OnBoxCorrect=本步有实体新压上"类型配对"的目标格：玩家压上 U、箱子压上 N（用户定稿口径；
    //玩家压 N、箱子压 U 也满足胜利条件，但不响归位音——胜利与音效是两条口径）
    public event Action OnMoveFailed;
    public event Action OnNormalMoved;
    public event Action OnCrossSpaceMoved;
    public event Action OnBoxCorrect;
    //通关事件：GameUIController 订阅后弹通关面板（参数=刚通关的关卡下标，0 起；解锁/日志在控制器这做，弹窗归 UI 层）
    public event Action<int> OnLevelCompleted;

    void Start()
    {
        view = GetComponent<GameView>();
        LoadLevel(0);//从第一关开始
    }

    //加载关卡（选关/重开共用的唯一入口）：重建数据与渲染、清空撤销历史。
    //正式入口：选关面板（游戏进场景即弹出）、通关面板"下一关"、（内部）重载当前关
    public void LoadLevel(int index)
    {
        if (Levels.All.Length == 0)
        {
            Debug.LogError("关卡表是空的：Levels.All 里没有任何关卡");
            return;
        }
        if (index < 0 || index >= Levels.All.Length)
        {
            Debug.LogError("关卡编号越界：第 " + (index + 1) + " 关（共 " + Levels.All.Length + " 关）");
            return;
        }
        currentLevelIndex = index;
        state = new GameState(Levels.All[index]);//读取地图数据
        engine = new MoveEngine(state);
        commandHistory.Clear();//撤销历史属于上一关，一并清空
        view.InitMap(state);//渲染初始地图（内部会清掉上一关残留的所有演出）
        Debug.Log("加载关卡 " + (index + 1) + "/" + Levels.All.Length + "：" + Levels.All[index].name);
    }
    #endregion

    #region 输入（键盘 + 鼠标）
    void Update()
    {
        //UI 面板（退出确认/选关）开着时冻住全部游戏输入：此刻的键盘鼠标属于面板，不属于游戏
        if (GameUIController.IsAnyPanelOpen) return;
        if (Input.GetKeyDown(KeyCode.Z))
        {
            Undo();
            return;//不执行后面的移动判定（避免冲突）
        }
        //重开本关（用户确认保留的正式功能；选关热键已移除：测试期的 N=下一关、数字键=跳关废弃，正式入口=选关面板）
        if (Input.GetKeyDown(KeyCode.R)) { LoadLevel(currentLevelIndex); return; }
        //鼠标：左键=视角进入点中的容器（只进一层），右键=视角退上一层（只动视角，玩家不动）
        if (Input.GetMouseButtonDown(0))
        {
            view.TryFocusContainerUnderMouse();
            return;
        }
        if (Input.GetMouseButtonDown(1))
        {
            view.FocusOutward();
            return;
        }
        Vector2Int dir = Vector2Int.zero;
        // 获取输入（注意：x 是行，向下递增；y 是列，向右递增）
        if (Input.GetKeyDown(KeyCode.W)) dir = new Vector2Int(-1, 0); // 上
        else if (Input.GetKeyDown(KeyCode.S)) dir = new Vector2Int(1, 0);  // 下
        else if (Input.GetKeyDown(KeyCode.A)) dir = new Vector2Int(0, -1); // 左
        else if (Input.GetKeyDown(KeyCode.D)) dir = new Vector2Int(0, 1);  // 右
        if (dir != Vector2Int.zero)
        {
            TryMove(dir);
        }
    }

    #endregion

    #region 命令执行与撤销（TryMove 薄壳 → engine 推导；Execute 登记历史；Undo 反向）
    //薄壳：转场闸门在这（要看 view），规则推导全部交给 engine——可行返回命令，null=本步无效
    private void TryMove(Vector2Int dir)
    {
        //0.5 秒转场动画播放中不接受键盘监听
        if (view.IsTransiting) return;
        MoveCommand cmd = engine.TryMove(dir);
        if (cmd != null) Execute(cmd);
        else OnMoveFailed?.Invoke();//失效移动（撞墙/推不动）：发布失败音效事件
    }

    private void Execute(MoveCommand walkCmd)
    {
        //执行前先拍快照：目标格的压住情况（用于差分出"本步新压上的"——归位音效的判定依据）
        TargetSnapshot before = SnapshotTargets();
        walkCmd.Execute(state);
        commandHistory.Push(walkCmd);
        //更新渲染
        view.UpdateVisuals(state, walkCmd.GetCrossSpaceBoxMoves(), walkCmd.IsRecursionTeleport);
        //这里我有疑惑，既然你都判断了，为什么不把这里的判断交给UpdateVisuals呢
        //递归幽灵箱渲染
        if (walkCmd.IsRecursionTeleport)
            view.PlayRecursionTeleport(walkCmd.TeleportIsBox, walkCmd.TeleportIsEnter, walkCmd.TeleportFromPos, walkCmd.TeleportToPos);
        PublishStepSounds(walkCmd, before);//统一发布本步的音效事件
        if (CheckWin())
        {
            LevelProgress.UnlockNext(currentLevelIndex);//通关解锁下一关（PlayerPrefs 持久化，选关面板据此刷新）
            Debug.Log("第" + (currentLevelIndex + 1) + "关正确");
            OnLevelCompleted?.Invoke(currentLevelIndex);//通知 UI：弹"顺利通关"面板
        }
    }

    /// <summary>
    /// 退回指令
    /// </summary>
    private void Undo()
    {
        //转场动画拒绝监听
        if (view.IsTransiting) return;
        if (commandHistory.Count > 0)
        {
            ICommand cmd = commandHistory.Pop();
            //撤销前快照：撤销也可能把玩家/箱子退回类型配对的目标格（差分方向与执行相同）
            TargetSnapshot before = SnapshotTargets();
            cmd.Undo(state);
            //取出指令中的跨箱记录
            List<MoveCommand.MoveInfo> cross = null;
            MoveCommand mc = cmd as MoveCommand;
            if (mc != null)
            {
                cross = mc.GetCrossSpaceBoxMoves();
                for (int i = 0; i < cross.Count; i++) cross[i] = cross[i].Reversed();
            }
            //判断是否是跨越空间的指令
            bool teleportUndo = mc != null && mc.IsRecursionTeleport;
            //撤销的传送步同样有 0.5 秒替身动画：整步统一 0.5 秒，防止别的物体 0.15 秒走完穿模
            view.UpdateVisuals(state, cross, teleportUndo);
            //同理，我认为这里的幽灵箱动画也可以由UpdateVisual来做判断
            if (teleportUndo)
                view.PlayRecursionTeleport(mc.TeleportIsBox, !mc.TeleportIsEnter, mc.TeleportToPos, mc.TeleportFromPos);
            //撤销在听感上也是一步移动：与执行共用同一套音效事件判定（撤销归位同样响归位音）
            if (mc != null) PublishStepSounds(mc, before);
        }
    }
    #endregion

    #region 胜利判定与目标格快照（归位音效共用）
    //胜利条件：本关所有地图上的每个 N（箱子目标）和 U（玩家目标）都要被"实体"压住。
    //实体 = 玩家 / 普通箱子 / 容器箱子 / 递归箱子，四种等价（玩家本质也是箱子）——
    //第2关终局玩家要自己站上一个 N、第3关要把容器推上 U、把 B 推上图2的 U，都是按这条规则设计的。
    //玩家只有一个：他当前在哪个空间，只有那个空间的格才可能被他压住
    //注意口径：胜利认"任意实体压任意目标"；归位音效只认"类型配对"（玩家压 U、箱子压 N）——
    //两套口径共用同一次扫描（SnapshotTargets），规则只写一份
    private bool CheckWin()
    {
        //胜利 = 已压住的目标格数 = 目标格总数（一个不缺）
        return SnapshotTargets().occupiedAny.Count == CountAllTargets();
    }

    //目标格快照：一次扫描同时算三份口径（键都是 空间ID+格坐标）
    //occupiedAny=被任意实体压住的目标格（胜利判定）
    //playerMatch=玩家压住的 U 格（归位音效口径；玩家只有一个，此集合最多一个元素）
    //boxMatch=箱子压住的 N 格（归位音效口径；普通/容器/递归箱都算"箱子"——非玩家实体就是箱子族）
    private class TargetSnapshot
    {
        public HashSet<(string, Vector2Int)> occupiedAny = new HashSet<(string, Vector2Int)>();
        public HashSet<(string, Vector2Int)> playerMatch = new HashSet<(string, Vector2Int)>();
        public HashSet<(string, Vector2Int)> boxMatch = new HashSet<(string, Vector2Int)>();
    }

    private TargetSnapshot SnapshotTargets()
    {
        TargetSnapshot snap = new TargetSnapshot();
        foreach (Space space in state.spaces.Values)
        {
            for (int row = 0; row < space.height; row++)
            {
                for (int col = 0; col < space.width; col++)
                {
                    TileType tile = MapTileDic.GetTileType(space.oneMap[row][col]);
                    if (tile != TileType.NeedBox && tile != TileType.NeedPlayer) continue;
                    Vector2Int pos = new Vector2Int(row, col);
                    if (!HasEntityOn(space, pos)) continue;
                    snap.occupiedAny.Add((space.spaceId, pos));
                    //类型配对分类：格上站着的不是玩家就是箱子族之一（实体不会重叠）
                    if (IsPlayerOn(space, pos))
                    {
                        if (tile == TileType.NeedPlayer) snap.playerMatch.Add((space.spaceId, pos));
                    }
                    else if (tile == TileType.NeedBox)
                    {
                        snap.boxMatch.Add((space.spaceId, pos));
                    }
                }
            }
        }
        return snap;
    }

    //统计本关所有地图上 N/U 目标格的总数（胜利判定的另一半）
    private int CountAllTargets()
    {
        int count = 0;
        foreach (Space space in state.spaces.Values)
        {
            for (int row = 0; row < space.height; row++)
            {
                for (int col = 0; col < space.width; col++)
                {
                    TileType tile = MapTileDic.GetTileType(space.oneMap[row][col]);
                    if (tile == TileType.NeedBox || tile == TileType.NeedPlayer) count++;
                }
            }
        }
        return count;
    }

    //玩家是否站在这个格上（快照分类用：不是玩家压的，就是箱子族之一压的）
    private bool IsPlayerOn(Space space, Vector2Int pos)
    {
        //玩家只有一个：只可能压住他当前所在空间里的格子
        return state.CurrentSpace.spaceId == space.spaceId && space.playerPos == pos;
    }

    //某个格子上是否站着任意实体（普通箱子/容器箱子/递归箱子/玩家）
    private bool HasEntityOn(Space space, Vector2Int pos)
    {
        if (space.boxPositions.Contains(pos)) return true;
        if (space.GetContainerBox(pos) != null) return true;
        if (space.recursionBox != null && space.recursionBox == pos) return true;
        return IsPlayerOn(space, pos);
    }
    #endregion

    #region 音效事件发布
    //一步（执行或撤销）完成后统一发布音效事件：
    //①类型配对的新压上才响归位音：玩家新压上 U、箱子新压上 N（玩家压 N、箱子压 U 只算胜利不算归位）；
    //②跨空间与普通移动二选一：OnCrossSpaceMoved 优先（有任意实体跨空间时不再算普通移动）
    private void PublishStepSounds(MoveCommand cmd, TargetSnapshot before)
    {
        TargetSnapshot now = SnapshotTargets();
        bool newPlayerMatch = false, newBoxMatch = false;
        foreach ((string, Vector2Int) cell in now.playerMatch)
        {
            if (!before.playerMatch.Contains(cell)) { newPlayerMatch = true; break; }
        }
        foreach ((string, Vector2Int) cell in now.boxMatch)
        {
            if (!before.boxMatch.Contains(cell)) { newBoxMatch = true; break; }
        }
        //只需要知道"有没有新配对上的"，响一次就够（玩家与箱子同一步各自归位也只响一声）
        if (newPlayerMatch || newBoxMatch) OnBoxCorrect?.Invoke();
        if (cmd.HasCrossSpaceMove()) OnCrossSpaceMoved?.Invoke();
        else OnNormalMoved?.Invoke();
    }
    #endregion
}