using System.Collections.Generic;
using UnityEngine;

public class GameController : MonoBehaviour
{
    private GameState state;
    private GameView view;//游戏渲染脚本
    private Stack<ICommand> commandHistory = new Stack<ICommand>();
    void Start()
    {
        state = new GameState();//地图初始数据
        view = GetComponent<GameView>();
        // 初始化地图
        view.InitMap(state);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z))
        {
            Undo();
            return;//不执行后面的移动判定（避免冲突）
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
        Vector2Int targetPos = state.playerPos + dir;
        //边界检测
        if (IsWall(targetPos)) return;
        //收集对应方向上的箱子
        List<int> boxesToPush = new List<int>();
        Vector2Int checkPos = targetPos;
        while (state.boxPositions.Contains(checkPos))
        {
            int boxIndex = state.boxPositions.IndexOf(checkPos);
            boxesToPush.Add(boxIndex);//存的是对应箱子的下标
            checkPos += dir; 
        }
        //检测箱子前面有没有空间
        if (IsWall(checkPos))
        {
            return;
        }
        //可以推
        MoveCommand cmd = new MoveCommand(state.playerPos, targetPos);
        //把箱子的数据记录下来
        foreach (int boxIndex in boxesToPush)
        {
            Vector2Int beforePos = state.boxPositions[boxIndex];
            Vector2Int afterPos = beforePos + dir;
            cmd.AddBoxMovement(boxIndex, beforePos, afterPos);
        }
        //执行命令（存入命令栈）
        cmd.Execute(state);
        commandHistory.Push(cmd);
        //渲染
        view.UpdateVisuals(state);
        if(CheckWin())
        {
            Debug.Log("恭喜通关");
        }
    }

    /// <summary>
    /// 退回指令
    /// </summary>
    private void Undo()
    {
        if (commandHistory.Count > 0)
        {
            commandHistory.Pop().Undo(state);
            view.UpdateVisuals(state);
        }
    }

    //撞墙（边界）检测
    private bool IsWall(Vector2Int pos)
    {
        if (pos.x < 0 || pos.x >= state.height || pos.y < 0 || pos.y >= state.width) return true;
        return MapTileDic.GetTileType(state.oneMap[pos.x][pos.y]) == TileType.Wall;
    }
    private bool CheckWin()
    {
        for (int row = 0; row < state.height; row++)
        {
            for (int col = 0; col < state.width; col++)
            {
                Vector2Int pos = new Vector2Int(row, col);
                TileType tile = MapTileDic.GetTileType(state.oneMap[row][col]);
                if (tile == TileType.NeedBox)
                {
                    if (!state.boxPositions.Contains(pos))
                        return false;
                }
                else if (tile == TileType.NeedPlayer)
                {
                    if (state.playerPos != pos)
                        return false;
                }
            }
        }
        return true;
    }
}