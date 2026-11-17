using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// 数据类，存储最基础的数据
/// </summary>
public class GameState
{
    //记录玩家和箱子的位置
    public int width;
    public int height;
    public Vector2Int playerPos;
    public List<Vector2Int> boxPositions = new List<Vector2Int>();
    public string[] oneMap = {
                "#########",
                "#1..B..0#",
                "#.......#",
                "#..BBB..#",
                "#.......#",
                "#..P....#",
                "#.......#",
                "#.0...00#",
                "#########"
        };//单张地图数据
    /*规定
     #：墙面  ‘.’：空气  B：普通箱子  P：玩家
     0：需要箱子  1：需要玩家 
     */

    public GameState()
    {
        //获取宽高
        height = oneMap.Length;
        width = oneMap[0].Length;
        //解析字符串，填入数据
        for(int x=0;x<height;x++)
        {
            for(int y=0;y<width;y++)
            {
                char c = oneMap[x][y];
                Vector2Int pos = new Vector2Int(x, y);
                switch (c)
                {
                    case 'P':
                        playerPos = pos;         // 玩家出生点
                        break;
                    case 'B':
                        boxPositions.Add(pos);   // 箱子出生点
                        break;
                    default:
                        break;
                }
            }
        }

    }
}