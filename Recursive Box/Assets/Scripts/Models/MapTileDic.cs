using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 地形/实体类型表
/// </summary>
public enum TileType
{
    Empty,        // '.' 空气
    Wall,         // '#' 墙面
    Box,          // 'B' 普通箱子
    ContainerBox, // '1~9'容器箱子（红，橙，黄，绿，青，蓝，紫，黑，白）
    RecursionBox, // 'D'递归箱子
    Player,       // 'P' 玩家
    NeedBox,    // 'N' 需要箱子
    NeedPlayer,  // 'U' 需要玩家
    Error        //错误情况
}

/// <summary>
/// 读地图：从字符到枚举
/// </summary>
public static class MapTileDic
{
    //字符映射到对应枚举
    public static TileType GetTileType(char c)
    {
        switch (c)
        {
            case '#': return TileType.Wall;
            case 'B': return TileType.Box;
            case 'P': return TileType.Player;
            case 'N': return TileType.NeedBox;
            case 'U': return TileType.NeedPlayer;
            case '.': return TileType.Empty;
            case 'D': return TileType.RecursionBox;
            default:
                if ('1' <= c && c <= '9') return TileType.ContainerBox;
                return TileType.Error;
        }
    }
}
