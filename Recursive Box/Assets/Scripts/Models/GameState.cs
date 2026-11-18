using System.Collections.Generic;
using UnityEngine;

public class GameState
{
    
    //地图字典(存储单个关卡的所有地图）
    public Dictionary<string, Space> spaces = new Dictionary<string, Space>();
    
    //玩家当前所在地图
    private string currentSpaceId;

    #region 权限控制
    //对外暴露属性：访问当前地图和地图ID
    public Space CurrentSpace => spaces[currentSpaceId];
    public string CurrentSpaceId => currentSpaceId;
    #endregion

    /* 地图规定
    //始终有一个主地图叫 "MainWorld"
    //数字 ： 1~9代表特殊箱子，每个字符对应一个小地图，方便表示映射
    //字母
    #：墙面  ‘.’：空气  B：普通箱子  P：玩家
    N：需要箱子  U：需要玩家 
    */


    /// <summary>
    /// 地图数据初始化
    /// </summary>
    public GameState()
    {
        //初始大地图
        string[] mainMap = {
            "#########",
            "#U......#",
            "#P......#",
            "#N.....1#",
            "#########"
        };
        Space innerSpace = new Space("MainWorld", mainMap);
        spaces.Add("MainWorld",innerSpace );
        currentSpaceId = "MainWorld";
        innerSpace.parentSpaceId = "NULL";//主地图没有父地图
        string[] timelyMap =
        {
            "#####",
            "#...#",
            "..B.#",
            "#...#",
            "#####"
        };
        innerSpace = new Space("1", timelyMap);
        innerSpace.parentSpaceId = "MainWorld";
        spaces.Add("1", innerSpace);
    }

    /// <summary>
    /// 对外提供安全切换空间的方法
    /// </summary>
    public void SwitchSpace(string targetSpaceId)
    {
        // 安全检查：如果字典里有这个空间，才允许切换
        if (spaces.ContainsKey(targetSpaceId))
        {
            currentSpaceId = targetSpaceId;
        }
        else
        {
            Debug.LogError($"空间切换失败：找不到名为 {targetSpaceId} 的空间！");
        }
    }
}