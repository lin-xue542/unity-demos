using System.Collections.Generic;
using UnityEngine;

public class GameState
{
    
    //地图字典(存储单个关卡的所有地图）
    public Dictionary<string, Space> spaces = new Dictionary<string, Space>();
    //玩家当前所在地图
    private string currentSpaceId;
    public Space CurrentSpace => spaces[currentSpaceId];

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
        /*
        #region  容器箱子的关卡
        //图一：初始大地图
        string[] mainMap = {
            "#######",
            "#U...##",
            "#....##",
            "#N.P.1#",
            "#....##",
            "#....##",
            "#######"
        };
        Space innerSpace = new Space("MainWorld", mainMap);
        spaces.Add("MainWorld",innerSpace );
        currentSpaceId = "MainWorld";
        innerSpace.parentSpaceId = "NULL";//主地图没有父地图

        //图二：箱子"1"的内部（西边开门，里面嵌着箱子"2"）
        string[] map1 =
        {
            "....#",
            "....#",
            "....2",
            "....#",
            "....#"
        };
        innerSpace = new Space("1", map1);
        innerSpace.parentSpaceId = "MainWorld";
        spaces.Add("1", innerSpace);

        //图三：箱子"2"的内部（北/西/南三边开门，里面嵌着箱子"3"）
        string[] map2 =
        {
            ".....",
            "...#.",
            "...#3",
            "...#.",
            "....."
        };
        innerSpace = new Space("2", map2);
        innerSpace.parentSpaceId = "1";
        spaces.Add("2", innerSpace);

        //图四：箱子"3"的内部（结构同图三，里面嵌着箱子"4"）
        string[] map3 =
        {
            ".....",
            "...#.",
            "...#4",
            "...#.",
            "....."
        };
        innerSpace = new Space("3", map3);
        innerSpace.parentSpaceId = "2";
        spaces.Add("3", innerSpace);

        //图五：箱子"4"的内部（西/东开门，里面嵌着箱子"5"）
        string[] map4 =
        {
            "#####",
            "#5...",
            ".....",
            "##...",
            "#####"
        };
        innerSpace = new Space("4", map4);
        innerSpace.parentSpaceId = "3";
        spaces.Add("4", innerSpace);

        //图六：箱子"5"的内部（东/南开门，里面有普通箱子 B）
        string[] map5 =
        {
            "#####",
            "#...#",
            "#.B..",
            "#...#",
            "##.##"
        };
        innerSpace = new Space("5", map5);
        innerSpace.parentSpaceId = "4";
        spaces.Add("5", innerSpace);
        
        #endregion
        */
        
        //递归箱子的关卡
        string[] mainMap = {
            "#########",
            "#..B...D#",
            "#.......#",
            "#.P..##.#",
            ".....#..#",
            "##.###..#",
            "##.#U#..#",
            "##...N###",
            "####.####"
        };
        Space innerSpace = new Space("MainWorld", mainMap);
        spaces.Add("MainWorld", innerSpace);
        currentSpaceId = "MainWorld";
        innerSpace.parentSpaceId = "NULL";//主地图没有父地图
        
        }

    /// <summary>
    /// 对外提供安全切换空间的方法
    /// </summary>
    public void SwitchSpace(string targetSpaceId)
    {
        //安全检查：如果字典里有这个空间，才允许切换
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


/*
地图
"#######"
"#U...##"
"#....##"
"#N.P.1#"
"#....##"
"#....##"
"#######"
图一
"....#"
"....#"
"....2"
"....#"
"....#"
图二
"....."
"...#."
"...#3"
"...#."
"....."
图三
"....."
"...#."
"...#4"
"...#."
"....."
图四
"#####"
"#5..."
"....."
"##..."
"#####"
图五
"#####"
"#...#"
"#.B.."
"#...#"
"##.##"
 */