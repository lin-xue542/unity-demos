using UnityEngine;

/// <summary>
/// 移动推导引擎：一步移动的全部规则推导（纯逻辑）。
/// 输入一个方向 → 输出一条构建好的 MoveCommand或 null（本步无效）。
/// 内部分三层：决策主流程（TryMove）→ 跨空间推力推导（连锁推动）→ 四类命令构建（走出/走进容器、走出/走进递归箱）。
/// GameController 负责把输入喂进来、把返回的命令执行进 GameState 并登记撤销历史。
/// </summary>
public class MoveEngine
{
    private readonly GameState state;//逻辑数据（引擎只读推导，写入只经返回的 MoveCommand）

    public MoveEngine(GameState state)
    {
        this.state = state;
    }

    #region 决策主流程（一步移动的判定顺序）
    //返回构建好的命令；返回 null = 本步无效
    //判定顺序：走出容器 → 走出递归地图 → 撞墙 → 推箱子（推不动兜底：走进容器/传送进递归箱）→ 空地正常走
    public MoveCommand TryMove(Vector2Int dir)
    {
        Space currentSpace = state.CurrentSpace;
        Vector2Int targetPos = currentSpace.playerPos + dir;

        //先判定"走出容器"：玩家站在当前地图的入口格上、朝外方向走
        //（必须放在撞墙检测前面：走出去的目标格在地图外，会被撞墙检测拦下来）
        //落点要是有箱子挡着，箱子会被一起往外推（在 TryBuildExitCommand 里处理）
        MoveCommand exitCmd = TryBuildExitCommand(dir);
        if (exitCmd != null) return exitCmd;

        //走出递归关卡的地图边界 → 传送到递归箱子旁边（也必须在撞墙检测前面）
        MoveCommand recursionExitCmd = TryBuildRecursionExitCommand(dir);
        if (recursionExitCmd != null) return recursionExitCmd;

        if (IsWall(targetPos)) return null;

        //是箱子 =》 先按"推"处理（推力自动跨空间传导：推入容器、推出容器、连锁推动）
        //容器箱子也一样：推得动就推走，推不动且玩家正对它的开口，才走"进入"分支
        //递归箱子也和普通箱子一样被推（实心的：推不动就是整步无效，没有"进入"分支）
        if (currentSpace.HasPuBox(targetPos)||currentSpace.GetContainerBox(targetPos)!=null||IsRecursionBoxAt(currentSpace, targetPos))
        {
            //不跨越空间的移动(玩家登记）
            MoveCommand cmd = new MoveCommand(
                currentSpace.spaceId, currentSpace.playerPos,
                currentSpace.spaceId, targetPos
            );
            if (TryAdvanceEntity(currentSpace, targetPos, dir, cmd, 0)) return cmd;
            //推不动：目标是开口正对自己的容器箱子时，走进它的世界
            MoveCommand enterCmd = TryBuildEnterCommand(dir, targetPos);
            if (enterCmd != null) return enterCmd;
            //推不动：目标是递归箱子时，传送进箱子——落到撞的那一侧的边界缺口（走出地图的逆操作）
            MoveCommand recursionEnterCmd = TryBuildRecursionEnterCommand(dir, targetPos);
            if (recursionEnterCmd != null) return recursionEnterCmd;
            return null;//推不动也进不去：本次移动无效
        }
        //没有箱子，正常移动
        MoveCommand walkCmd = new MoveCommand(
            currentSpace.spaceId, currentSpace.playerPos,
            currentSpace.spaceId, targetPos
        );
        return walkCmd;
    }
    #endregion

    #region 跨空间推箱子（推入容器 / 推出容器 / 连锁推动）
    //核心思路：推动前先把整条链（可能跨好几个空间）完整推导一遍，
    //全部可行才登记进命令执行；任何一环被挡住，整步移动无效（原子性）

    /// <summary>
    /// 把 S 空间 pos 格上的箱子（普通箱子、容器箱子或递归箱子）往 d 方向推一格。
    /// 落点可能还在 S，也可能被推进另一个容器、或被推出到父地图。
    /// 成功返回 true，箱子的移动已登记进 cmd。
    /// </summary>
    private bool TryAdvanceEntity(Space S, Vector2Int pos, Vector2Int d, MoveCommand cmd, int depth)
    {
        bool isContainer = S.GetContainerBox(pos) != null;
        bool isRecursion = IsRecursionBoxAt(S, pos);
        if (!TryArrive(S, pos + d, d, out Space toSpace, out Vector2Int toPos, cmd, depth)) return false;
        if (isContainer) cmd.AddContainerMovement(S.spaceId, pos, toSpace.spaceId, toPos);
        else if (isRecursion) cmd.AddRecursionMovement(S.spaceId, pos, toSpace.spaceId, toPos);
        else cmd.AddBoxMovement(S.spaceId, pos, toSpace.spaceId, toPos);
        return true;
    }

    /// <summary>
    /// 推导"一个箱子沿方向 d 要进入 (S, cell) 这格"能不能成立，成立时给出最终落点。
    /// cell 是空地 → 落在这；
    /// cell 是普通箱子 → 让它先走一步（连锁），自己落它腾出的格子；
    /// cell 是递归箱子 → 同样传导推力把它推走（实心的，推不动整步失败）；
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
        //1. 越界：推力穿过了本地图边缘的缺口（入口）→ 推出到外面继续推导
        if (cell.x < 0 || cell.x >= S.height || cell.y < 0 || cell.y >= S.width)
            return TryArriveOutside(S, cell, d, out toSpace, out toPos, cmd, depth + 1);
        //2. 墙：墙就是墙，实心的推不动（箱子只能从边缘缺口被推出去，不能穿墙）
        if (MapTileDic.GetTileType(S.oneMap[cell.x][cell.y]) == TileType.Wall)
        {
            return false;
        }
        //3. 空地：直接落在这（递归箱子占的格子也不算空地）
        if (!S.HasPuBox(cell) && S.GetContainerBox(cell) == null && !IsRecursionBoxAt(S, cell))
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
        //5. 递归箱子：先像普通箱子一样传导推力——推得动就把它推走，自己落它腾出的格子；
        //推不动 → 来推的箱子被"推入"递归箱子：落到 -d 那一侧的边界缺口格（走进箱子的逆操作）
        if (IsRecursionBoxAt(S, cell))
        {
            if (TryAdvanceEntity(S, cell, d, cmd, depth + 1))
            {
                toSpace = S;
                toPos = cell;
                return true;
            }
            if (TryGetRecursionDoor(S, d, out Vector2Int rDoor) && rDoor != S.playerPos && rDoor != cell - d)
            {
                bool rOk = TryArrive(S, rDoor, d, out toSpace, out toPos, cmd, depth + 1);
                if (rOk) cmd.MarkRecursionTeleport(true, true, cell - d, rDoor);//箱子走进箱子：缩小动画
                return rOk;
            }
            return false;//推不动、那一侧也没有缺口：整步失败
        }
        //6. 容器箱子：和普通箱子一样先传导推力——推得动就把它推走，自己落它腾出的格子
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
    /// 推力穿过了 S 边缘的缺口往外走（cell=穿出去的越界格）：
    /// 容器关卡：落点 = 父地图里"装着 S 的容器箱子"的 d 侧那一格，父地图里可能继续连锁；
    /// 递归关卡：落点 = 递归箱子的 d 侧那一格——箱子被推出地图和玩家走出地图是同一条规则
    /// </summary>
    private bool TryArriveOutside(Space S, Vector2Int cell, Vector2Int d, out Space toSpace, out Vector2Int toPos, MoveCommand cmd, int depth)
    {
        toSpace = null;
        toPos = Vector2Int.zero;
        //递归关卡：主地图外面是"递归箱子的旁边"，推力穿出边界就传送到箱子 d 侧
        if (S.parentSpaceId == "NULL" || !state.spaces.ContainsKey(S.parentSpaceId))
        {
            if (S.recursionBox == null) return false;//主地图外面没有世界，推不出去
            Vector2Int landing = S.recursionBox.Value + d;
            if (landing == cell - d) return false;//落点是它自己的出口格：出不去（会套成环）
            if (landing == S.playerPos) return false;//落点是玩家站着的位置：推不过去
            bool ok = TryArrive(S, landing, d, out toSpace, out toPos, cmd, depth);
            if (ok) cmd.MarkRecursionTeleport(true, false, cell - d, toPos);//箱子走出地图：放大动画
            return ok;
        }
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

    #region 命令构建：走出/走进容器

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
        if (parent.HasPuBox(landing) || parent.GetContainerBox(landing) != null || IsRecursionBoxAt(parent, landing))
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
        if (inner.HasPuBox(doorPos) || inner.GetContainerBox(doorPos) != null || IsRecursionBoxAt(inner, doorPos))
        {
            if (!TryAdvanceEntity(inner, doorPos, dir, cmd, 0)) return null;
        }
        return cmd;
    }
    #endregion

    #region 命令构建：走出/走进递归箱（传送）

    /// <summary>
    /// 构建"走出递归关卡地图边界"的传送命令
    /// 规则（和走出容器同款）：玩家站在地图边界的缺口格上、朝地图外走
    /// 落点 = 递归箱子朝走的方向那一格；
    /// 落点的墙/箱子连锁交给 TryArrive 统一推导——和推箱子走的是同一条规则
    /// </summary>
    private MoveCommand TryBuildRecursionExitCommand(Vector2Int dir)
    {
        Space cur = state.CurrentSpace;
        Vector2Int next = cur.playerPos + dir;
        //朝地图外走才算"出去"（玩家能站上的边界格一定是缺口）
        if (next.x >= 0 && next.x < cur.height && next.y >= 0 && next.y < cur.width) return null;
        //递归关卡才有的规则（关卡里只有一个递归箱子）
        if (cur.recursionBox == null) return null;
        //落点：递归箱子朝走的方向那一格（必须在地图内，墙/箱子连锁由 TryArrive 统一处理）
        Vector2Int landing = cur.recursionBox.Value + dir;
        if (landing.x < 0 || landing.x >= cur.height || landing.y < 0 || landing.y >= cur.width) return null;
        MoveCommand cmd = new MoveCommand(cur.spaceId, cur.playerPos, cur.spaceId, landing);
        if (!TryArrive(cur, landing, dir, out Space _, out Vector2Int _, cmd, 0)) return null;
        cmd.MarkRecursionTeleport(false, false, cur.playerPos, landing);//玩家走出地图：放大动画
        return cmd;
    }

    /// <summary>
    /// 构建"走进递归箱子"的传送命令（走出地图的逆操作）
    /// 规则：撞到的是推不动的递归箱子 → 玩家传送到"撞上的那一侧"对应的地图边界缺口格；
    /// 缺口格被箱子占着就把它往地图内推一格（推不动整步失败，玩家留在原地）
    /// </summary>
    private MoveCommand TryBuildRecursionEnterCommand(Vector2Int dir, Vector2Int targetPos)
    {
        Space cur = state.CurrentSpace;
        if (!IsRecursionBoxAt(cur, targetPos)) return null;//目标格不是递归箱子
        //撞上的是箱子 -dir 那一面：从哪侧撞进去，就落到那一侧边界的缺口格
        if (!TryGetRecursionDoor(cur, dir, out Vector2Int door)) return null;//那一侧整条边都是墙：进不去
        MoveCommand cmd = new MoveCommand(cur.spaceId, cur.playerPos, cur.spaceId, door);
        //缺口格被箱子占着 → 交给 TryArrive 统一连锁（往地图内推；推不动整步失败）
        if (!TryArrive(cur, door, dir, out Space _, out Vector2Int _, cmd, 0)) return null;
        cmd.MarkRecursionTeleport(false, true, cur.playerPos, door);//玩家走进箱子：缩小动画
        return cmd;
    }

    /// <summary>
    /// 找递归箱传送的"进出口"：朝 dir 撞上递归箱的 -dir 面，
    /// 对应的进出口就是 -dir 那条边上的缺口格（非墙的边界格）。
    /// 有多个缺口取离递归箱子最近的；整条边都是墙则没有门（进不去）
    /// </summary>
    private bool TryGetRecursionDoor(Space S, Vector2Int dir, out Vector2Int door)
    {
        door = Vector2Int.zero;
        if (S.recursionBox == null) return false;
        Vector2Int box = S.recursionBox.Value;
        Vector2Int best = Vector2Int.zero;
        int bestDist = int.MaxValue;
        int count = dir.y != 0 ? S.height : S.width;
        for (int i = 0; i < count; i++)
        {
            Vector2Int cell;
            if (dir == new Vector2Int(0, 1)) cell = new Vector2Int(i, 0);//向东撞西面 → 西边一列
            else if (dir == new Vector2Int(0, -1)) cell = new Vector2Int(i, S.width - 1);//向西撞东面
            else if (dir == new Vector2Int(1, 0)) cell = new Vector2Int(0, i);//向南撞北面 → 北边一行
            else if (dir == new Vector2Int(-1, 0)) cell = new Vector2Int(S.height - 1, i);//向北撞南面
            else return false;
            if (MapTileDic.GetTileType(S.oneMap[cell.x][cell.y]) == TileType.Wall) continue;
            int dist = Mathf.Abs(cell.x - box.x) + Mathf.Abs(cell.y - box.y);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = cell;
            }
        }
        if (bestDist == int.MaxValue) return false;
        door = best;
        return true;
    }
    #endregion

    #region 工具
    //撞墙（边界）检测
    private bool IsWall(Vector2Int pos)
    {
        //越界直接视为墙（防止箱子推到地图边缘缺口时数组越界报错）
        if (pos.x < 0 || pos.x >= state.CurrentSpace.height || pos.y < 0 || pos.y >= state.CurrentSpace.width)
            return true;
        return MapTileDic.GetTileType(state.CurrentSpace.oneMap[pos.x][pos.y]) == TileType.Wall;
    }

    //某个位置是不是递归箱子（每关只有一个，位置存在 Space.recursionBox 里）
    private bool IsRecursionBoxAt(Space s, Vector2Int pos)
    {
        return s.recursionBox != null && s.recursionBox == pos;
    }
    #endregion
}
