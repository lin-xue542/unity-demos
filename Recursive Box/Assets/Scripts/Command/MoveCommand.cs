using UnityEngine;
using System.Collections.Generic;

public class MoveCommand : ICommand
{
    // 记录玩家移动前后的位置
    private Vector2Int playerBeforePos;
    private Vector2Int playerAfterPos;

    // 核心：用字典记录【所有】发生位移的箱子
    // Key = 箱子在 List 中的索引，Value = 箱子当时的位置
    private Dictionary<int, Vector2Int> boxBeforePositions = new Dictionary<int, Vector2Int>();
    private Dictionary<int, Vector2Int> boxAfterPositions = new Dictionary<int, Vector2Int>();

    // 构造函数：直接接收玩家移动前后的坐标
    public MoveCommand(Vector2Int playerBefore, Vector2Int playerAfter)
    {
        playerBeforePos = playerBefore;
        playerAfterPos = playerAfter;
    }

    /// <summary>
    /// 提供给外部的方法：把推动的箱子加进记录里
    /// </summary>
    public void AddBoxMovement(int boxIndex, Vector2Int beforePos, Vector2Int afterPos)
    {
        boxBeforePositions[boxIndex] = beforePos;
        boxAfterPositions[boxIndex] = afterPos;
    }

    public void Execute(GameState state)
    {
        // 应用玩家位置
        state.playerPos = playerAfterPos;

        // 应用所有箱子的位置
        foreach (var kvp in boxAfterPositions)
        {
            state.boxPositions[kvp.Key] = kvp.Value;
        }
    }

    public void Undo(GameState state)
    {
        // 还原玩家位置
        state.playerPos = playerBeforePos;
        // 还原所有箱子的位置
        foreach (var kvp in boxBeforePositions)
        {
            state.boxPositions[kvp.Key] = kvp.Value;
        }
    }
}