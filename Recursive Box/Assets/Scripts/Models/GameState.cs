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
    /// 地图数据初始化：从关卡数据（LevelData）构建所有空间，父地图关系自动推导
    /// </summary>
    public GameState(LevelData level)
    {

        //1. 主地图（固定 ID：MainWorld）
        Space main = new Space("MainWorld", level.mainMap);
        main.parentSpaceId = "NULL";//主地图没有父地图
        spaces.Add("MainWorld", main);
        currentSpaceId = "MainWorld";

        //2. 容器箱子的内部地图（key 就是空间 ID，和父图里写的数字一致）
        foreach (KeyValuePair<string, string[]> kv in level.innerMaps)
        {
            if (kv.Value == null || kv.Value.Length == 0)
            {
                Debug.LogError("关卡数据错误：地图 " + kv.Key + " 内容为空");
                continue;
            }
            if (kv.Key == "MainWorld" || spaces.ContainsKey(kv.Key))
            {
                Debug.LogError("关卡数据错误：地图 ID " + kv.Key + " 重复定义");
                continue;
            }
            spaces.Add(kv.Key, new Space(kv.Key, kv.Value));
        }

        //3. 自动推导父地图：哪张图里写了数字 k，图 k 的父就是哪张图
        //（关卡数据里不用手写 parentSpaceId——数字本身就表达了"谁装着谁"）
        //注意：必须扫关卡原始字符串——Space 构造时数字已被替换成 '.'，oneMap 里扫不到了
        DeriveParents(level.mainMap, "MainWorld");
        foreach (KeyValuePair<string, string[]> kv in level.innerMaps)
        {
            DeriveParents(kv.Value, kv.Key);
        }
        //内部地图没被任何数字引用 → 孤儿地图（不会被渲染），提示关卡数据可能写漏了
        foreach (KeyValuePair<string, string[]> kv in level.innerMaps)
        {
            if (spaces[kv.Key].parentSpaceId == null)
                Debug.LogWarning("关卡数据警告：地图 " + kv.Key + " 没有被任何数字引用，不会渲染");
        }
    }

    //扫描一张地图的原始字符串：每个数字字符都指向一张内部地图，把那张图的父设为本图
    private void DeriveParents(string[] mapRows, string ownerId)
    {
        for (int x = 0; x < mapRows.Length; x++)
        {
            for (int y = 0; y < mapRows[x].Length; y++)
            {
                char c = mapRows[x][y];
                if (c < '1' || c > '9') continue;//不是容器编号
                string target = c.ToString();
                if (target == ownerId)
                {
                    Debug.LogError("关卡数据错误：地图 " + ownerId + " 引用了自己（数字 " + target + "）");
                    continue;
                }
                if (!spaces.ContainsKey(target))
                {
                    Debug.LogError("关卡数据错误：地图 " + ownerId + " 引用了不存在的容器箱 " + target + "（innerMaps 里没有 key=\"" + target + "\"）");
                    continue;
                }
                Space targetSpace = spaces[target];
                if (targetSpace.parentSpaceId != null)
                {
                    Debug.LogWarning("关卡数据警告：容器箱 " + target + " 被多次引用（" + targetSpace.parentSpaceId + " 和 " + ownerId + "）——一个箱子只能出现在一张地图的一个格子");
                }
                targetSpace.parentSpaceId = ownerId;
            }
        }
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

