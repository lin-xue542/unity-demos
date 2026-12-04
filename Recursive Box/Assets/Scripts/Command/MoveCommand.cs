using System.Collections.Generic;
using UnityEngine;

public class MoveCommand : ICommand
{
    //玩家移动信息
    private MoveInfo playerMove;
    //箱子移动信息
    private List<MoveInfo> boxMoves = new List<MoveInfo>();
    //容器箱子的移动记录
    private List<MoveInfo> containerMoves = new List<MoveInfo>();
    //递归箱子的移动记录
    private List<MoveInfo> recursionMoves = new List<MoveInfo>();

    // 传入玩家移动前的状态
    public MoveCommand(string pFromSpace, Vector2Int pFromPos, string pToSpace, Vector2Int pToPos)
    {
        playerMove = new MoveInfo(pFromSpace, pFromPos, pToSpace, pToPos);
    }

    //添加被推动的箱子记录
    public void AddBoxMovement(string fromSpaceId, Vector2Int fromPos, string toSpaceId, Vector2Int toPos)
    {
        boxMoves.Add(new MoveInfo(fromSpaceId, fromPos, toSpaceId, toPos));
    }

    //添加被推动的容器箱子记录
    public void AddContainerMovement(string fromSpaceId, Vector2Int fromPos, string toSpaceId, Vector2Int toPos)
    {
        containerMoves.Add(new MoveInfo(fromSpaceId, fromPos, toSpaceId, toPos));
    }

    //添加被推动的递归箱子记录
    public void AddRecursionMovement(string fromSpaceId, Vector2Int fromPos, string toSpaceId, Vector2Int toPos)
    {
        recursionMoves.Add(new MoveInfo(fromSpaceId, fromPos, toSpaceId, toPos));
    }

    #region 递归箱传送
    //标记本命令里有一次"递归箱传送"
    public bool IsRecursionTeleport { get; private set; }
    public bool TeleportIsBox { get; private set; }//传送的是箱子/玩家  true/false
    public bool TeleportIsEnter { get; private set; }//走进/走出递归箱子 true/false
    public Vector2Int TeleportFromPos { get; private set; }//传送起点格
    public Vector2Int TeleportToPos { get; private set; }//传送落点格

    //递归项跨空间记录方法
    public void MarkRecursionTeleport(bool isBox, bool isEnter, Vector2Int fromPos, Vector2Int toPos)
    {
        IsRecursionTeleport = true;
        TeleportIsBox = isBox;
        TeleportIsEnter = isEnter;
        TeleportFromPos = fromPos;
        TeleportToPos = toPos;
    }
    #endregion

    
    //表示单个箱子移动信息
    public class MoveInfo
    {
        public string FromSpaceId;
        public Vector2Int FromPos;
        public string ToSpaceId;
        public Vector2Int ToPos;
        public MoveInfo(string fromSpace, Vector2Int fromPos, string toSpace, Vector2Int toPos)
        {
            FromSpaceId = fromSpace;
            FromPos = fromPos;
            ToSpaceId = toSpace;
            ToPos = toPos;
        }
        //定义反向位移（用于撤销操作）
        public MoveInfo Reversed()
        {
            return new MoveInfo(ToSpaceId, ToPos, FromSpaceId, FromPos);
        }
    }

    //本步是否有实体跨越空间：玩家/箱子/容器/递归箱的任意一条记录 From≠To，或标记了递归传送。
    //供音效（跨空间音 vs 普通移动音）使用的统一判定——玩家进出容器、箱子推入/推出容器、
    //递归传送（落点同空间但跨越世界，靠 IsRecursionTeleport 标记）都算"跨越空间"
    public bool HasCrossSpaceMove()
    {
        if (IsRecursionTeleport) return true;
        if (playerMove.FromSpaceId != playerMove.ToSpaceId) return true;
        foreach (MoveInfo box in boxMoves) if (box.FromSpaceId != box.ToSpaceId) return true;
        foreach (MoveInfo container in containerMoves) if (container.FromSpaceId != container.ToSpaceId) return true;
        foreach (MoveInfo recursion in recursionMoves) if (recursion.FromSpaceId != recursion.ToSpaceId) return true;
        return false;
    }

    //得到所有跨箱子移动信息(方便外部播放动画)
    public List<MoveInfo> GetCrossSpaceBoxMoves()
    {
        List<MoveInfo> result = new List<MoveInfo>();
        foreach (MoveInfo box in boxMoves)
        {
            if (box.FromSpaceId != box.ToSpaceId)
            {
                result.Add(new MoveInfo(box.FromSpaceId, box.FromPos, box.ToSpaceId, box.ToPos));
            }
        }
        return result;
    }


    public void Execute(GameState state)
    {
        //玩家移动
        if (playerMove.FromSpaceId != playerMove.ToSpaceId)
        {
            //玩家切换空间
            state.SwitchSpace(playerMove.ToSpaceId);
        }
        state.CurrentSpace.playerPos = playerMove.ToPos;

        //箱子移动
        //原位替换而不是 Remove+Add：必须保持 boxPositions 的列表顺序稳定——
        //渲染端（SceneTree.SyncSpace）按 boxObjs[i] 与 boxPositions[i] 的下标对应来滑动，
        //Remove+Add 会把被推过的箱子挪到列表尾部，多箱连推时下标错位，
        //表现为"1号箱滑向2号箱的终点、3号箱滑向1号箱的终点"这种循环错位渲染。
        //分两步执行，不依赖登记顺序（连推链上 A 的终点=B 的起点，单遍边找边换会有歧义）：
        //①同空间：先在"没动过的列表"上解析每条记录的原下标（此时各起点唯一），再统一原位替换；
        //②跨空间：逐条即时 RemoveAt+Add（两端数量变化会触发整列表重摆+幽灵箱动画，不依赖下标）
        int[] fromIdx = new int[boxMoves.Count];
        for (int i = 0; i < boxMoves.Count; i++)
        {
            fromIdx[i] = state.spaces[boxMoves[i].FromSpaceId].boxPositions.IndexOf(boxMoves[i].FromPos);
        }
        for (int i = 0; i < boxMoves.Count; i++)
        {
            var box = boxMoves[i];
            if (box.FromSpaceId != box.ToSpaceId) continue;
            if (fromIdx[i] < 0)
            {
                Debug.LogError($"箱子移动登记失败：在 {box.FromSpaceId} 的 {box.FromPos} 找不到箱子");
                continue;
            }
            state.spaces[box.FromSpaceId].boxPositions[fromIdx[i]] = box.ToPos;//原位替换，顺序不变
        }
        for (int i = 0; i < boxMoves.Count; i++)
        {
            var box = boxMoves[i];
            if (box.FromSpaceId == box.ToSpaceId) continue;
            var list = state.spaces[box.FromSpaceId].boxPositions;
            int idx = list.IndexOf(box.FromPos);
            if (idx < 0)
            {
                Debug.LogError($"箱子移动登记失败：在 {box.FromSpaceId} 的 {box.FromPos} 找不到箱子");
                continue;
            }
            list.RemoveAt(idx);//跨空间：从源地图移出
            state.spaces[box.ToSpaceId].boxPositions.Add(box.ToPos);//加入目标地图
        }

        //容器箱子移动
        foreach (var c in containerMoves)
        {
            //按登记的起点找到对应的容器实例
            Space fromSpace = state.spaces[c.FromSpaceId];
            ContainerBox container = fromSpace.GetContainerBox(c.FromPos);
            if (container == null)
            {
                Debug.LogError($"容器移动登记失败：在 {c.FromSpaceId} 的 {c.FromPos} 找不到容器");
                continue;
            }
            container.position = c.ToPos;
            //跨空间时把容器从一个地图的列表搬到另一个地图的列表
            if (c.FromSpaceId != c.ToSpaceId)
            {
                fromSpace.containerBoxList.Remove(container);
                state.spaces[c.ToSpaceId].containerBoxList.Add(container);
            }
        }
        //递归箱子移动
        foreach (var r in recursionMoves)
        {
            state.spaces[r.ToSpaceId].recursionBox = r.ToPos;
        }
    }

    public void Undo(GameState state)
    {
        //撤销递归箱子移动（和执行顺序相反：最先撤）
        for (int i = recursionMoves.Count - 1; i >= 0; i--)
        {
            state.spaces[recursionMoves[i].FromSpaceId].recursionBox = recursionMoves[i].FromPos;
        }
        //撤销容器箱子移动（和执行顺序相反：先撤容器，再撤箱子，最后撤玩家）
        for (int i = containerMoves.Count - 1; i >= 0; i--)
        {
            var c = containerMoves[i];
            //按登记的终点找到对应的容器实例
            Space toSpace = state.spaces[c.ToSpaceId];
            ContainerBox container = toSpace.GetContainerBox(c.ToPos);
            if (container == null)
            {
                Debug.LogError($"容器撤销失败：在 {c.ToSpaceId} 的 {c.ToPos} 找不到容器");
                continue;
            }
            container.position = c.FromPos;
            if (c.FromSpaceId != c.ToSpaceId)
            {
                toSpace.containerBoxList.Remove(container);
                state.spaces[c.FromSpaceId].containerBoxList.Add(container);
            }
        }
        //撤销箱子移动（与 Execute 对称：也保持列表顺序稳定，不依赖登记顺序）
        //撤销方向是"终点找回来"：①跨空间条目先即时移回（此时同空间条目还没恢复，无重名歧义）；
        //②同空间条目再即时按终点定位、原位替换回起点（恢复的是各自后方格，互不重名）
        for (int i = 0; i < boxMoves.Count; i++)
        {
            var box = boxMoves[i];
            if (box.FromSpaceId == box.ToSpaceId) continue;
            var list = state.spaces[box.ToSpaceId].boxPositions;
            int idx = list.IndexOf(box.ToPos);
            if (idx < 0)
            {
                Debug.LogError($"箱子撤销失败：在 {box.ToSpaceId} 的 {box.ToPos} 找不到箱子");
                continue;
            }
            list.RemoveAt(idx);//跨空间：从目标地图移出
            state.spaces[box.FromSpaceId].boxPositions.Add(box.FromPos);//放回源地图
        }
        for (int i = 0; i < boxMoves.Count; i++)
        {
            var box = boxMoves[i];
            if (box.FromSpaceId != box.ToSpaceId) continue;
            var list = state.spaces[box.ToSpaceId].boxPositions;
            int idx = list.IndexOf(box.ToPos);
            if (idx < 0)
            {
                Debug.LogError($"箱子撤销失败：在 {box.ToSpaceId} 的 {box.ToPos} 找不到箱子");
                continue;
            }
            list[idx] = box.FromPos;//同空间：原位替换回去
        }
        //撤销玩家移动
        if (playerMove.FromSpaceId != playerMove.ToSpaceId)
        {
            state.SwitchSpace(playerMove.FromSpaceId);
        }
        state.CurrentSpace.playerPos = playerMove.FromPos;
    }
}