using System.Collections.Generic;
using UnityEngine;

public class GameView : MonoBehaviour
{
    //1.提供一个=渲染静态地图的方法
    //2.对外提供一个更新玩家和箱子渲染的方法
    private GameObject player;//玩家预制体
    private GameObject puBox;//箱子预制体
    private GameObject wall;//墙预制体
    private GameObject needBox;//“需要箱子”预制体
    private GameObject needPlayer;//"需要玩家"预制体

    private GameObject playerObj;//玩家实体
    private List<GameObject> puBoxObjs=new List<GameObject>();//箱子实体
    private GameState cachedState;//存储实时地图，方便使用

    private Transform staticRoot;  // 专门放静态墙/目标点
    private Transform dynamicRoot; // 专门放玩家/箱子

    private void Awake()
    {
        player = Resources.Load<GameObject>("Prefabs/Player");
        puBox = Resources.Load<GameObject>("Prefabs/PuBox");
        wall = Resources.Load<GameObject>("Prefabs/Wall");
        needBox = Resources.Load<GameObject>("Prefabs/NeedBox");
        needPlayer = Resources.Load<GameObject>("Prefabs/NeedPlayer");

        // 核心改动：动态创建两个空物体作为分层容器
        staticRoot = new GameObject("Static_Layer").transform;
        staticRoot.SetParent(transform); 
        dynamicRoot = new GameObject("Dynamic_Layer").transform;
        dynamicRoot.SetParent(transform);
    }

    /// <summary>
    /// 初始地图渲染
    /// </summary>
    /// <param name="gameState">逻辑地图</param>
    public void InitMap(GameState gameState)
    {
        cachedState = gameState;
        //gameState.oneMap
        for(int row = 0;row  < cachedState.CurrentSpace.oneMap.Length;row++)
        {
            for(int col = 0; col < cachedState.CurrentSpace.oneMap[row].Length;col++)
            {
                TileType c = MapTileDic.GetTileType(cachedState.CurrentSpace.oneMap[row][col]);
                Vector3 pos = LogicToWorld(new Vector2Int(row, col));
                switch (c)
                {
                    case TileType.Wall:
                        Instantiate(wall, pos, Quaternion.identity, staticRoot);
                        break;
                    case TileType.NeedPlayer:
                        Instantiate(needPlayer, pos, Quaternion.identity, staticRoot);
                        break;
                    case TileType.NeedBox:
                        Instantiate(needBox, pos, Quaternion.identity, staticRoot);
                        break;
                    default:
                        //玩家和箱子不做处理
                        break;
                }
            }
        }
        Vector3 pos1 = LogicToWorld(gameState.CurrentSpace.playerPos);
        playerObj = Instantiate(player, pos1, Quaternion.identity,dynamicRoot);
        puBoxObjs.Clear();//防止重复调用（后期也可能有用）
        for(int i=0;i<gameState.CurrentSpace.boxPositions.Count;i++)
        {
            pos1 = LogicToWorld(gameState.CurrentSpace.boxPositions[i]);
            puBoxObjs.Add(Instantiate(puBox, pos1, Quaternion.identity,dynamicRoot));
        }
    }
    /// <summary>
    /// 用于计算数据对应的实际位置
    /// </summary>
    /// <param name="logicPos">逻辑下标</param>
    /// <returns></returns>
    private Vector3 LogicToWorld(Vector2Int logicPos)
    {
        // 计算中心点（使用 float 避免整数除法丢失精度，虽然奇数是整除的，但好习惯）
        float centerX = (cachedState.CurrentSpace.width - 1) / 2.0f;
        float centerY = (cachedState.CurrentSpace.height - 1) / 2.0f;
        // Y 是列，向右递增。减去中心点，向左变负数，向右变正数。
        float worldX = logicPos.y - centerX;
        // X 是行，向下递增。中心行减去当前行，保证第 0 行在最上方（正数）。
        float worldY = centerY - logicPos.x;
        return new Vector3(worldX, worldY, 0);
    }


    /// <summary>
    /// 更新动态物体（玩家和箱子）的位置
    /// </summary>
    public void UpdateVisuals(GameState state)
    {
        cachedState = state;

        // 1. 更新玩家位置
        if (playerObj != null)
        {
            playerObj.GetComponent<MoveBox>().MoveTo(LogicToWorld(cachedState.CurrentSpace.playerPos));
        }

        // 2. 更新所有箱子位置
        for (int i = 0; i < cachedState.CurrentSpace.boxPositions.Count; i++)
        {
            // 防止越界报错（理论上数据层和渲染层箱子数量一致）
            if (i < puBoxObjs.Count)
            {
                puBoxObjs[i].GetComponent<MoveBox>().MoveTo(LogicToWorld(cachedState.CurrentSpace.boxPositions[i]));
            }
        }
    }
}