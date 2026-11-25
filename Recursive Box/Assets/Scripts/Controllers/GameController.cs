using System.Collections.Generic;
using UnityEngine;

public class GameController : MonoBehaviour
{
    #region 字段与初始化
    private GameState state;//数据
    private GameView view;//游戏渲染脚本
    private MoveEngine engine;//移动推导引擎：单步移动的所有规则
    private Stack<ICommand> commandHistory = new Stack<ICommand>();//指令栈
    void Start()
    {
        state = new GameState();//读取地图数据
        engine = new MoveEngine(state);
        view = GetComponent<GameView>();
        // 渲染初始地图
        view.InitMap(state);
    }
    #endregion

    #region 输入（键盘 + 鼠标）
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z))
        {
            Undo();
            return;//不执行后面的移动判定（避免冲突）
        }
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
    }

    private void Execute(MoveCommand walkCmd)
    {
        walkCmd.Execute(state);
        commandHistory.Push(walkCmd);
        //更新渲染
        view.UpdateVisuals(state, walkCmd.GetCrossSpaceBoxMoves(), walkCmd.IsRecursionTeleport);
        //这里我有疑惑，既然你都判断了，为什么不把这里的判断交给UpdateVisuals呢
        //递归幽灵箱渲染
        if (walkCmd.IsRecursionTeleport)
            view.PlayRecursionTeleport(walkCmd.TeleportIsBox, walkCmd.TeleportIsEnter, walkCmd.TeleportFromPos, walkCmd.TeleportToPos);
        if (CheckWin()) Debug.Log("恭喜通关");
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
        }
    }
    #endregion

    #region 胜利判定
    private bool CheckWin()
    {
        //检查所有空间的胜利条件：容器内部的目标点也要满足
        //（把箱子推进容器里压住里面的目标，人在外面也算赢）
        foreach (Space space in state.spaces.Values)
        {
            for (int row = 0; row < space.height; row++)
            {
                for (int col = 0; col < space.width; col++)
                {
                    Vector2Int pos = new Vector2Int(row, col);
                    TileType tile = MapTileDic.GetTileType(space.oneMap[row][col]);
                    if (tile == TileType.NeedBox)
                    {
                        if (!space.boxPositions.Contains(pos))
                            return false;
                    }
                    else if (tile == TileType.NeedPlayer)
                    {
                        //玩家只有一个：只有他当前所在的空间里的 U 格才可能被满足
                        if (state.CurrentSpace.spaceId != space.spaceId || space.playerPos != pos)
                            return false;
                    }
                }
            }
        }
        return true;
    }
    #endregion
}