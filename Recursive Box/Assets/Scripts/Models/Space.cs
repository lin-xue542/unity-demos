using System.Collections.Generic;
using UnityEngine;
using static UnityEditor.PlayerSettings;


/// <summary>
/// 存单张地图的数据
/// </summary>
public class Space
{
    #region 静态地图数据
    public string spaceId; //我的地图ID
    public int width;   //宽
    public int height;  //高
    public string[] oneMap;//地图数据
    #endregion

    #region  箱子数据（动态）
    public Vector2Int playerPos;//玩家位置
    public List<ContainerBox> containerBoxList = new List<ContainerBox>();//复杂箱子的地图ID+位置
    public List<Vector2Int> boxPositions = new List<Vector2Int>();//普通箱子位置
    #endregion

    #region 父地图
    public string parentSpaceId;
    #endregion

    #region 判断是否存在箱子
    //判断某个位置是否有普通箱子
    public bool HasPuBox(Vector2Int pos)
    {
        if (boxPositions.Contains(pos)) return true;//如果是普通箱子
        return false;
    }
    //返回对应特殊箱子
    public ContainerBox GetContainerBox(Vector2Int pos)
    {
        for (int i = 0; i < containerBoxList.Count; i++)
        {
            if (containerBoxList[i].position == pos) return containerBoxList[i];//返回对应箱子
        }
        return null;
    }
    #endregion

    //提供读取地图的方法
    public Space(string id, string[] mapData)
    {
        spaceId = id;
        oneMap = (string[])mapData.Clone();//拷贝地图数据，方便修改
                                           //获取宽高
        height = oneMap.Length;
        width = oneMap[0].Length;
        //解析字符串，填入数据
        for (int x = 0; x < height; x++)
        {
            char[] rowChars = oneMap[x].ToCharArray();
            for (int y = 0; y < width; y++)
            {
                TileType temp = MapTileDic.GetTileType(rowChars[y]);
                Vector2Int pos = new Vector2Int(x, y);
                switch (temp)
                {
                    case TileType.Player:
                        playerPos = pos;         // 玩家出生点
                        rowChars[y] = '.';
                        break;
                    case TileType.Box:
                        boxPositions.Add(pos);   // 箱子出生点
                        rowChars[y] = '.';
                        break;
                    case TileType.ContainerBox:
                        containerBoxList.Add(new ContainerBox(pos, rowChars[y].ToString()));
                        rowChars[y] = '.';
                        break;
                    default:
                        break;
                }
            }
            oneMap[x] = new string(rowChars);
        }
    }
}

/// <summary>
/// 容器箱子类
/// </summary>
public class ContainerBox
{
    public string containerId;    // 地图ID
    public Vector2Int position;   // 当前所在位置坐标
    //父地图本身暂时不用存，在哪个List就说明在哪个父地图

    /// <summary>
    /// 初始化
    /// </summary>
    /// <param name="pos">所在位置</param>
    /// <param name="id">映射的地图ID</param>
    public ContainerBox(Vector2Int pos, string id)
    {
        containerId = id;
        position = pos;
    }
}

/*
public bool CanPush(Vector2Int dir)
{
//地图行列必须是奇数
int centerX = height / 2;
int centerY = width / 2;
Vector2Int startPos = new Vector2Int(0,0);
if (dir == new Vector2Int(0, -1)) startPos = new Vector2Int(centerX, width - 1);//左方向进入
else if (dir == new Vector2Int(1, 0)) startPos = new Vector2Int(height - 1, centerY);//下方向进入
else if (dir == new Vector2Int(0, 1)) startPos = new Vector2Int(centerX, 0);//右方向进入
else if (dir == new Vector2Int(-1, 0)) startPos = new Vector2Int(0, centerY);//上方向进入
else
{
    Debug.Log("推箱子方向error");
    return false;
}
//如果是墙
if (MapTileDic.GetTileType(oneMap[startPos.x][startPos.y]) == TileType.Wall) return false;
//收集对应方向上的箱子(操作有些多余？）：这里情况也较为复杂，需要提前留出空位，让新箱子进入地图
List<int> boxesToPush = new List<int>();
Vector2Int checkPos = startPos;
while (boxPositions.Contains(checkPos))
{
    int boxIndex = boxPositions.IndexOf(checkPos);
    boxesToPush.Add(boxIndex);//存的是对应箱子的下标
    checkPos += dir;
}
//如果箱子前面是墙
if (MapTileDic.GetTileType(oneMap[startPos.x][startPos.y]) == TileType.Wall) return false;//这里其实存在特殊情况需要复杂判断（递归实现连续间隔两个空间的箱子运动），先保留
//可以推
return true;
}
*/


