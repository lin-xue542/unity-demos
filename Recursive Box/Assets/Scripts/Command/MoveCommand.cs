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
        foreach (var box in boxMoves)
        {
            // 从源空间移除箱子
            Space fromSpace = state.spaces[box.FromSpaceId];//找到原地图
            fromSpace.boxPositions.Remove(box.FromPos); //普通箱子的方式
            // 加入到目标空间
            Space toSpace = state.spaces[box.ToSpaceId];
            toSpace.boxPositions.Add(box.ToPos);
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
        //撤销箱子移动
        for (int i = boxMoves.Count - 1; i >= 0; i--)
        {
            var box = boxMoves[i];
            // 从目标空间移除
            Space toSpace = state.spaces[box.ToSpaceId];
            toSpace.boxPositions.Remove(box.ToPos);
            // 放回源空间
            Space fromSpace = state.spaces[box.FromSpaceId];
            fromSpace.boxPositions.Add(box.FromPos);
        }
        //撤销玩家移动
        if (playerMove.FromSpaceId != playerMove.ToSpaceId)
        {
            state.SwitchSpace(playerMove.FromSpaceId);
        }
        state.CurrentSpace.playerPos = playerMove.FromPos;
    }
}