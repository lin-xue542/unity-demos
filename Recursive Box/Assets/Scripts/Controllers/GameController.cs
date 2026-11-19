using System.Collections.Generic;
using UnityEngine;

public class GameController : MonoBehaviour
{
    private GameState state;
    private GameView view;//游戏渲染脚本
    private Stack<ICommand> commandHistory = new Stack<ICommand>();
    void Start()
    {
        state = new GameState();//读取地图数据
        view = GetComponent<GameView>();
        // 渲染初始地图
        view.InitMap(state);
    }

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

    private void TryMove(Vector2Int dir)
    {
        //0.5 秒转场动画播放中不接受键盘监听：连点不会中断转场，动画完整播完后再接受下一步
        if (view.IsTransiting) return;
        Space currentSpace = state.CurrentSpace;
        Vector2Int targetPos = currentSpace.playerPos + dir;

        //先判定"走出容器"：玩家站在当前地图的入口格上、朝外方向走
        //（必须放在撞墙检测前面：走出去的目标格在地图外，会被撞墙检测拦下来）
        //落点要是有箱子挡着，箱子会被一起往外推（在 TryBuildExitCommand 里处理）
        MoveCommand exitCmd = TryBuildExitCommand(dir);
        if (exitCmd != null)
        {
            Execute(exitCmd);
            return;
        }

        if (IsWall(targetPos)) return;

        //是箱子 =》 先按"推"处理（推力自动跨空间传导：推入容器、推出容器、连锁推动）
        //容器箱子也一样：推得动就推走，推不动且玩家正对它的开口，才走"进入"分支
        if (currentSpace.HasPuBox(targetPos)||currentSpace.GetContainerBox(targetPos)!=null)
        {
            //不跨越空间的移动(玩家登记）
            MoveCommand cmd = new MoveCommand(
                currentSpace.spaceId, currentSpace.playerPos,
                currentSpace.spaceId, targetPos
            );
            if (TryAdvanceEntity(currentSpace, targetPos, dir, cmd, 0))
            {
                Execute(cmd);
                return;
            }
            //推不动：目标是开口正对自己的容器箱子时，走进它的世界
            MoveCommand enterCmd = TryBuildEnterCommand(dir, targetPos);
            if (enterCmd != null) Execute(enterCmd);
            return;//推不动也进不去：本次移动无效
        }
        //没有箱子，正常移动
        MoveCommand walkCmd = new MoveCommand(
            currentSpace.spaceId, currentSpace.playerPos,
            currentSpace.spaceId, targetPos
        );
        Execute(walkCmd);
    }

    #region 跨空间推箱子（推入容器 / 推出容器 / 连锁推动）
    //核心思路：推动前先把整条链（可能跨好几个空间）完整推导一遍，
    //全部可行才登记进命令执行；任何一环被挡住，整步移动无效（原子性）

    /// <summary>
    /// 把 S 空间 pos 格上的箱子（普通箱子或容器箱子）往 d 方向推一格。
    /// 落点可能还在 S，也可能被推进另一个容器、或被推出到父地图。
    /// 成功返回 true，箱子的移动已登记进 cmd。
    /// </summary>
    private bool TryAdvanceEntity(Space S, Vector2Int pos, Vector2Int d, MoveCommand cmd, int depth)
    {
        bool isContainer = S.GetContainerBox(pos) != null;
        if (!TryArrive(S, pos + d, d, out Space toSpace, out Vector2Int toPos, cmd, depth)) return false;
        if (isContainer) cmd.AddContainerMovement(S.spaceId, pos, toSpace.spaceId, toPos);
        else cmd.AddBoxMovement(S.spaceId, pos, toSpace.spaceId, toPos);
        return true;
    }

    /// <summary>
    /// 推导"一个箱子沿方向 d 要进入 (S, cell) 这格"能不能成立，成立时给出最终落点。
    /// cell 是空地 → 落在这；
    /// cell 是普通箱子 → 让它先走一步（连锁），自己落它腾出的格子；
    /// cell 是容器箱子 → 和普通箱子一样先传导推力把它推走，自己跟上；
    ///   推不动且撞的那面（-d 边）中心是缺口 → 来推的箱子被"推进"容器，落点=边中心格；
    /// cell 是越界（穿过边缘缺口）→ 推力穿出当前空间，到父地图继续推导；
    /// cell 是墙 → 实心的，推不动，失败。
    /// </summary>
    private bool TryArrive(Space S, Vector2Int cell, Vector2Int d, out Space toSpace, out Vector2Int toPos, MoveCommand cmd, int depth)
    {
        toSpace = null;
        toPos = Vector2Int.zero;
        //安全阀：防止推导无限递归（比如以后做"包含自己的箱子"）
        if (depth > 64)
        {
            Debug.LogError("推箱子推导层数超过 64，已按失败处理");
            return false;
        }
        //1. 越界：推力穿过了本地图边缘的缺口（入口）→ 推出到父地图
        if (cell.x < 0 || cell.x >= S.height || cell.y < 0 || cell.y >= S.width)
            return TryArriveOutside(S, d, out toSpace, out toPos, cmd, depth + 1);
        //2. 墙：墙就是墙，实心的推不动（箱子只能从边缘缺口被推出去，不能穿墙）
        if (MapTileDic.GetTileType(S.oneMap[cell.x][cell.y]) == TileType.Wall)
        {
            return false;
        }
        //3. 空地：直接落在这
        if (!S.HasPuBox(cell) && S.GetContainerBox(cell) == null)
        {
            toSpace = S;
            toPos = cell;
            return true;
        }
        //4. 普通箱子：让它先走一步（递归连锁），自己落它腾出来的格子
        if (S.HasPuBox(cell))
        {
            if (!TryAdvanceEntity(S, cell, d, cmd, depth + 1)) return false;
            toSpace = S;
            toPos = cell;
            return true;
        }
        //5. 容器箱子：和普通箱子一样先传导推力——推得动就把它推走，自己落它腾出的格子
        ContainerBox C = S.GetContainerBox(cell);
        if (TryAdvanceEntity(S, cell, d, cmd, depth + 1))
        {
            toSpace = S;
            toPos = cell;
            return true;
        }
        //推不动 + 撞的那面（-d 方向的边）中心格是缺口 → 来推的箱子被"推进"容器，落点=边中心格
        if (state.spaces.ContainsKey(C.containerId))
        {
            Space innerC = state.spaces[C.containerId];
            if (innerC.TryGetFaceDoor(-d, out Vector2Int e))
            {
                return TryArrive(innerC, e, d, out toSpace, out toPos, cmd, depth + 1);
            }
        }
        return false;//推不动、也不是门：失败
    }

    /// <summary>
    /// 推力穿过了 S 边缘的缺口往外走：
    /// 落点 = 父地图里"装着 S 的容器箱子"的 d 侧那一格，父地图里可能继续连锁
    /// </summary>
    private bool TryArriveOutside(Space S, Vector2Int d, out Space toSpace, out Vector2Int toPos, MoveCommand cmd, int depth)
    {
        toSpace = null;
        toPos = Vector2Int.zero;
        //主地图外面没有世界，推不出去
        if (S.parentSpaceId == "NULL" || !state.spaces.ContainsKey(S.parentSpaceId)) return false;
        Space parent = state.spaces[S.parentSpaceId];
        //找到父地图里装着 S 的那个容器箱子
        ContainerBox selfBox = null;
        for (int i = 0; i < parent.containerBoxList.Count; i++)
        {
            if (parent.containerBoxList[i].containerId == S.spaceId)
            {
                selfBox = parent.containerBoxList[i];
                break;
            }
        }
        if (selfBox == null)
        {
            Debug.LogError("推箱子出界失败：父地图 " + parent.spaceId + " 里找不到容器 " + S.spaceId);
            return false;
        }
        //落点：容器箱子的 d 侧，父地图里继续推导
        return TryArrive(parent, selfBox.position + d, d, out toSpace, out toPos, cmd, depth);
    }
    #endregion

    /// <summary>
    /// 尝试构建"走出容器"的命令
    /// 规则：玩家站在地图边界的缺口格上、朝地图外走（任意缺口都能出）
    /// 落点 = 父地图里"装着自己的容器"朝走的方向那一格；
    /// 落点被箱子占着就把它也推走（推不动整步失败）
    /// </summary>
    private MoveCommand TryBuildExitCommand(Vector2Int dir)
    {
        Space cur = state.CurrentSpace;
        Vector2Int next = cur.playerPos + dir;
        //朝地图外走才算"出去"（玩家能站上的边界格一定是缺口）
        if (next.x >= 0 && next.x < cur.height && next.y >= 0 && next.y < cur.width) return null;
        //必须挂在某个父地图里（主地图走不出去）
        if (cur.parentSpaceId == "NULL" || !state.spaces.ContainsKey(cur.parentSpaceId)) return null;
        Space parent = state.spaces[cur.parentSpaceId];
        //在父地图里找到"装着当前地图"的那个容器箱子
        ContainerBox self = null;
        for (int i = 0; i < parent.containerBoxList.Count; i++)
        {
            if (parent.containerBoxList[i].containerId == cur.spaceId)
            {
                self = parent.containerBoxList[i];
                break;
            }
        }
        if (self == null)
        {
            Debug.LogError("走出容器失败：父地图 " + parent.spaceId + " 里找不到容器 " + cur.spaceId);
            return null;
        }
        //落点：容器箱子朝走的方向那一格
        Vector2Int landing = self.position + dir;
        //落点必须在父地图范围内且不是墙，否则出不去
        if (landing.x < 0 || landing.x >= parent.height || landing.y < 0 || landing.y >= parent.width) return null;
        if (MapTileDic.GetTileType(parent.oneMap[landing.x][landing.y]) == TileType.Wall) return null;
        MoveCommand cmd = new MoveCommand(cur.spaceId, cur.playerPos, parent.spaceId, landing);
        //落点被箱子占着 → 把它也往外推一格（推不动则整步失败，玩家留在门口）
        if (parent.HasPuBox(landing) || parent.GetContainerBox(landing) != null)
        {
            if (!TryAdvanceEntity(parent, landing, dir, cmd, 0)) return null;
        }
        return cmd;
    }

    /// <summary>
    /// 构建"走进容器"的命令
    /// 只在容器箱子推不动时被调用（推得动按普通箱子推走，不走这里）
    /// 规则：撞到的那条边（-dir 方向的边）中心格是缺口才算门；
    /// 进门落在那条边的中心格；门口格被箱子占着就把它往里推一格（推不动整步失败）
    /// </summary>
    private MoveCommand TryBuildEnterCommand(Vector2Int dir, Vector2Int targetPos)
    {
        Space cur = state.CurrentSpace;
        ContainerBox target = cur.GetContainerBox(targetPos);
        if (target == null) return null;//目标格不是容器箱子
        //必须能找到对应的内部地图
        if (!state.spaces.ContainsKey(target.containerId)) return null;
        Space inner = state.spaces[target.containerId];
        //玩家朝 dir 走，撞上的是箱子 -dir 那条边：边中心格是缺口才是门
        if (!inner.TryGetFaceDoor(-dir, out Vector2Int doorPos)) return null;
        //登记：玩家走到容器内部的门口格
        MoveCommand cmd = new MoveCommand(cur.spaceId, cur.playerPos, inner.spaceId, doorPos);
        //门口格被箱子占着 → 把它往里推一格（连带连锁）
        if (inner.HasPuBox(doorPos) || inner.GetContainerBox(doorPos) != null)
        {
            if (!TryAdvanceEntity(inner, doorPos, dir, cmd, 0)) return null;
        }
        return cmd;
    }

    private void Execute(MoveCommand walkCmd)
    {
        walkCmd.Execute(state);
        commandHistory.Push(walkCmd);
        //把跨空间的箱子移动记录传给视图，用来播放 0.5 秒穿梭动画
        view.UpdateVisuals(state, walkCmd.GetCrossSpaceBoxMoves());
        if (CheckWin()) Debug.Log("恭喜通关");
    }
    /// <summary>
    /// 退回指令
    /// </summary>
    private void Undo()
    {
        //撤销也是键盘操作：转场动画播放中同样不接受，避免中断转场
        if (view.IsTransiting) return;
        if (commandHistory.Count > 0)
        {
            ICommand cmd = commandHistory.Pop();
            cmd.Undo(state);
            //撤销时跨空间的箱子从"原终点"滑回"原起点"，记录反过来传给视图
            List<MoveCommand.MoveInfo> cross = null;
            if (cmd is MoveCommand mc)
            {
                cross = mc.GetCrossSpaceBoxMoves();
                for (int i = 0; i < cross.Count; i++) cross[i] = cross[i].Reversed();
            }
            view.UpdateVisuals(state, cross);
        }
    }

    //撞墙（边界）检测
    private bool IsWall(Vector2Int pos)
    {
        //越界直接视为墙（防止箱子推到地图边缘缺口时数组越界报错）
        if (pos.x < 0 || pos.x >= state.CurrentSpace.height || pos.y < 0 || pos.y >= state.CurrentSpace.width)
            return true;
        return MapTileDic.GetTileType(state.CurrentSpace.oneMap[pos.x][pos.y]) == TileType.Wall;
    }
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
                        if (state.CurrentSpaceId != space.spaceId || space.playerPos != pos)
                            return false;
                    }
                }
            }
        }
        return true;
    }
}