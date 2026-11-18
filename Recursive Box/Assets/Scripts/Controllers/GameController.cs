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
        Space currentSpace = state.CurrentSpace;
        Vector2Int targetPos = currentSpace.playerPos + dir;
        if (IsWall(targetPos)) return;

        //是箱子=》收集路径
        if (currentSpace.HasPuBox(targetPos)||currentSpace.GetContainerBox(targetPos)!=null)
        {
            List<Vector2Int> boxPath = new List<Vector2Int>();
            bool hasContainer = false;
            Vector2Int checkPos = targetPos;
            //直到检测到前方不是箱子
            while (currentSpace.HasPuBox(targetPos) || currentSpace.GetContainerBox(targetPos)!=null)
            {
                boxPath.Add(checkPos);
                // 如果遇到容器箱子，标记 bool
                if (currentSpace.GetContainerBox(targetPos)!=null)
                {
                    hasContainer = true;
                }
                checkPos += dir;
            }
            if (IsWall(checkPos))
            {
                if (hasContainer)
                {
                    // （有容器箱子，撞墙了）：你要求先不写的复杂逻辑
                    // 这里暂时直接 return，防止报错
                    return;
                }
                else
                {
                    return;
                }
            }
            //不跨越空间的移动(玩家登记）
            MoveCommand cmd = new MoveCommand(
                currentSpace.spaceId, currentSpace.playerPos,
                currentSpace.spaceId, targetPos
            );

            // 遍历 list 数组（所有箱子登记）
            foreach (var pos in boxPath)
            {
                Vector2Int nextPos = pos + dir;
                // 检查这个箱子是不是容器箱子
                ContainerBox container = currentSpace.GetContainerBox(pos);
                if (container != null)
                { 
                    //容器箱子(登记)
                    // 是容器箱子，记录它的移动（注意：这里我们暂时只在 Command 里处理普通箱子的数据）
                    // 严谨的做法是 MoveCommand 里也要能记录容器的移动
                    // 为了让代码跑通，这里先做数据层面的直接修改，后续补进 Command
                    container.position = nextPos;
                }
                else
                {
                    //普通箱子（登记）
                    cmd.AddBoxMovement(currentSpace.spaceId, pos, currentSpace.spaceId, nextPos);
                }
            }
            // 执行
            Execute(cmd);
            return;
        }
        //没有箱子，正常移动
        MoveCommand walkCmd = new MoveCommand(
            currentSpace.spaceId, currentSpace.playerPos,
            currentSpace.spaceId, targetPos
        );
        Execute(walkCmd);
    }

    private void Execute(MoveCommand walkCmd)
    {
        walkCmd.Execute(state);
        commandHistory.Push(walkCmd);
        view.UpdateVisuals(state);
        if (CheckWin()) Debug.Log("恭喜通关");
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
       return MapTileDic.GetTileType(state.CurrentSpace.oneMap[pos.x][pos.y]) == TileType.Wall;
    }
    private bool CheckWin()
    {
        for (int row = 0; row < state.CurrentSpace.height; row++)
        {
            for (int col = 0; col < state.CurrentSpace.width; col++)
            {
                Vector2Int pos = new Vector2Int(row, col);
                TileType tile = MapTileDic.GetTileType(state.CurrentSpace.oneMap[row][col]);
                if (tile == TileType.NeedBox)
                {
                    if (!state.CurrentSpace.boxPositions.Contains(pos))
                        return false;
                }
                else if (tile == TileType.NeedPlayer)
                {
                    if (state.CurrentSpace.playerPos != pos)
                        return false;
                }
            }
        }
        return true;
    }
}