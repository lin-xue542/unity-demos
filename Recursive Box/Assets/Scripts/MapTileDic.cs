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
    Player,       // 'P' 玩家
    NeedBox,    // '0' 需要箱子
    NeedPlayer  // '1' 需要玩家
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
            case '0': return TileType.NeedBox;
            case '1': return TileType.NeedPlayer;
            default: return TileType.Empty;
        }
    }
}
