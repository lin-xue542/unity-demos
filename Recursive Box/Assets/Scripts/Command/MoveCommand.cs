using System.Collections.Generic;
using UnityEngine;

public class MoveCommand : ICommand
{
    //玩家移动的前后位置
    private string playerFromSpace;
    private Vector2Int playerFromPos;

    private string playerToSpace;
    private Vector2Int playerToPos;

    // 箱子移动的前后位置（跨空间版本）
    private List<BoxMoveRecord> boxMoves = new List<BoxMoveRecord>();

    // 传入玩家移动前的状态
    public MoveCommand(string pFromSpace, Vector2Int pFromPos, string pToSpace, Vector2Int pToPos)
    {
        playerFromSpace = pFromSpace;
        playerFromPos = pFromPos;
        playerToSpace = pToSpace;
        playerToPos = pToPos;
    }

    //添加被推动的箱子记录
    public void AddBoxMovement(string fromSpaceId, Vector2Int fromPos, string toSpaceId, Vector2Int toPos)
    {
        boxMoves.Add(new BoxMoveRecord(fromSpaceId, fromPos, toSpaceId, toPos));
    }

    public void Execute(GameState state)
    {
        //玩家移动
        if (playerFromSpace != playerToSpace)
        {
            //gamestate内置安全切换地图的方法（我感觉意义不大）
            state.SwitchSpace(playerToSpace);
        }
        state.CurrentSpace.playerPos = playerToPos;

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
    }

    public void Undo(GameState state)
    {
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
        if (playerFromSpace != playerToSpace)
        {
            state.SwitchSpace(playerFromSpace);
        }
        state.CurrentSpace.playerPos = playerFromPos;
    }

    //记录箱子的单次移动
    private class BoxMoveRecord
    {
        public string FromSpaceId;
        public Vector2Int FromPos;
        public string ToSpaceId;
        public Vector2Int ToPos;
        public BoxMoveRecord(string fromSpace, Vector2Int fromPos, string toSpace, Vector2Int toPos)
        {
            FromSpaceId = fromSpace;
            FromPos = fromPos;
            ToSpaceId = toSpace;
            ToPos = toPos;
        }
    }
}