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

    //音效/通关事件：控制器在关键节点发布到事件中心（只管"发生了什么"），订阅方（MusicMgr/UI 等）自己决定怎么响应
    //E_Move_Failed=失效移动（撞墙推不动；转场中被闸掉的按键不算，那不是玩家的有效尝试）
    //E_Normal_Moved=普通移动成功（含推箱，本步没有任何实体跨越空间）
    //E_Cross_Space_Moved=本步有实体跨越空间（玩家进出容器、箱子推入/推出容器、递归传送）
    //E_Box_Correct=本步有实体新压上"类型配对"的目标格：玩家压上 U、箱子压上 N
    //E_Level_Completed=通关（参数=刚通关的关卡下标，0 起；解锁/日志在控制器这做，弹窗归 UI 层）

    void Start()
    {
        view = GetComponent<GameView>();
        MusicMgr.Instance.PlayBKMusic("BGM");//直接跑游戏场景（开发调试）也补一份 BGM；从主界面进来时已在播，不会重头
        RegisterInput();//输入管理：注册键位 + 订阅输入事件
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

    #region 输入（InputMgr 统一检测按键 → 事件中心分发 → 本类响应）
    //进游戏场景时注册键位（InputMgr 是全局单例，进场景重新注册即覆盖旧键位）；销毁时退订
    private void RegisterInput()
    {
        //键盘：方向（WASD）+ 回溯（Z）+ 重开本关（R）；鼠标：左键=视角进容器，右键=视角退一层
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Up, KeyCode.W, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Down, KeyCode.S, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Left, KeyCode.A, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Right, KeyCode.D, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Undo, KeyCode.Z, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeKeyboardInfo(E_EventType.E_Input_Restart, KeyCode.R, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeMouseInfo(E_EventType.E_Input_LeftClick, 0, InputInfo.E_InputType.Down);
        InputMgr.Instance.ChangeMouseInfo(E_EventType.E_Input_RightClick, 1, InputInfo.E_InputType.Down);
        InputMgr.Instance.StartOrCloseInputMgr(true);//开启输入检测

        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Up, OnInputUp);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Down, OnInputDown);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Left, OnInputLeft);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Right, OnInputRight);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Undo, OnInputUndo);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_Restart, OnInputRestart);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_LeftClick, OnInputLeftClick);
        EventCenter.Instance.AddEventListener(E_EventType.E_Input_RightClick, OnInputRightClick);
    }

    private void OnDestroy()
    {
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Up, OnInputUp);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Down, OnInputDown);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Left, OnInputLeft);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Right, OnInputRight);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Undo, OnInputUndo);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_Restart, OnInputRestart);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_LeftClick, OnInputLeftClick);
        EventCenter.Instance.RemoveEventListener(E_EventType.E_Input_RightClick, OnInputRightClick);
    }

    //UI 面板（退出确认/选关/通关）开着时冻住全部游戏输入：此刻的键盘鼠标属于面板，不属于游戏
    private bool InputBlocked
    {
        get { return GameUIController.IsAnyPanelOpen; }
    }

    private void OnInputUp() { MoveByDir(new Vector2Int(-1, 0)); } // 上（x 是行，向下递增）
    private void OnInputDown() { MoveByDir(new Vector2Int(1, 0)); }  // 下
    private void OnInputLeft() { MoveByDir(new Vector2Int(0, -1)); } // 左（y 是列，向右递增）
    private void OnInputRight() { MoveByDir(new Vector2Int(0, 1)); }  // 右

    private void MoveByDir(Vector2Int dir)
    {
        if (InputBlocked) return;
        TryMove(dir);
    }

    private void OnInputUndo()
    {
        if (InputBlocked) return;
        Undo();
    }

    //重开本关（用户确认保留的正式功能；选关热键已移除：测试期的 N=下一关、数字键=跳关废弃，正式入口=选关面板）
    private void OnInputRestart()
    {
        if (InputBlocked) return;
        LoadLevel(currentLevelIndex);
    }

    //鼠标：左键=视角进入点中的容器（只进一层），右键=视角退上一层（只动视角，玩家不动）
    private void OnInputLeftClick()
    {
        if (InputBlocked) return;
        view.TryFocusContainerUnderMouse();
    }

    private void OnInputRightClick()
    {
        if (InputBlocked) return;
        view.FocusOutward();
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
        else EventCenter.Instance.EventTrigger(E_EventType.E_Move_Failed);//失效移动（撞墙/推不动）：发布失败音效事件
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
            EventCenter.Instance.EventTrigger(E_EventType.E_Level_Completed, currentLevelIndex);//通知 UI：弹"顺利通关"面板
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
    //胜利条件（类型配对）：玩家必须压住所有 U（玩家目标），箱子（普通/容器/递归）必须压住所有 N（箱子目标）——
    //每个目标格都被对应类型的实体压住才算通关；玩家压 N、箱子压 U 一律不算。
    //玩家只有一个：他当前在哪个空间，只有那个空间的格才可能被他压住
    //胜利与归位音效同一口径（SnapshotTargets 一次扫描，规则只写一份）
    private bool CheckWin()
    {
        //胜利 = 类型配对的格数 = 目标格总数（一个不缺）
        TargetSnapshot snap = SnapshotTargets();
        return snap.playerMatch.Count + snap.boxMatch.Count == CountAllTargets();
    }
    //目标格快照：一次扫描同时算两份口径（键都是 空间ID+格坐标）
    //playerMatch=玩家压住的 U 格（胜利判定 + 归位音效；玩家只有一个，此集合最多一个元素）
    //boxMatch=箱子压住的 N 格（胜利判定 + 归位音效；普通/容器/递归箱都算"箱子"——非玩家实体就是箱子族）
    private class TargetSnapshot
    {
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
        if (newPlayerMatch || newBoxMatch) EventCenter.Instance.EventTrigger(E_EventType.E_Box_Correct);
        if (cmd.HasCrossSpaceMove()) EventCenter.Instance.EventTrigger(E_EventType.E_Cross_Space_Moved);
        else EventCenter.Instance.EventTrigger(E_EventType.E_Normal_Moved);
    }
    #endregion
}