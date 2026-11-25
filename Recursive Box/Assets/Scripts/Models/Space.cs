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
    public List<ContainerBox> containerBoxList = new List<ContainerBox>();//容器箱子
    public List<Vector2Int> boxPositions = new List<Vector2Int>();//普通箱子
    //递归箱子的限制：
    //1.递归箱子只有一个
    //2.有递归箱子的关卡只有一张地图：主地图(当然也就没有容器箱子）
    public Vector2Int? recursionBox;//递归箱子的位置（null=本关没有递归箱：改成可空，"== null"的判断才有"没有"的含义）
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

    /// <summary>
    /// 判断/获取某条边的"门口格"：返回对应方向是否存在入口，以及对应的Vector2Int坐标
    /// dir 取值：(-1,0)上 (1,0)下 (0,-1)左 (0,1)右
    /// </summary>
    public bool TryGetFaceDoor(Vector2Int dir, out Vector2Int doorPos)
    {
        int cx = height / 2;
        int cy = width / 2;
        if (dir == new Vector2Int(-1, 0)) doorPos = new Vector2Int(0, cy);//上边缘
        else if (dir == new Vector2Int(1, 0)) doorPos = new Vector2Int(height - 1, cy);//下边缘
        else if (dir == new Vector2Int(0, -1)) doorPos = new Vector2Int(cx, 0);//左边缘
        else if (dir == new Vector2Int(0, 1)) doorPos = new Vector2Int(cx, width - 1);//右边缘
        else
        {
            doorPos = Vector2Int.zero;//非正常情况
            return false;
        }
        return MapTileDic.GetTileType(oneMap[doorPos.x][doorPos.y]) != TileType.Wall;
    }

    //拷贝地图的方法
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
                    case TileType.ContainerBox:  //容器箱子
                        containerBoxList.Add(new ContainerBox(pos, rowChars[y].ToString()));
                        rowChars[y] = '.';
                        break;
                    case TileType.RecursionBox: //递归箱子
                        recursionBox = pos;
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
    public string containerId;    // 箱子对应的地图ID
    public Vector2Int position;   // 当前所在位置坐标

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


