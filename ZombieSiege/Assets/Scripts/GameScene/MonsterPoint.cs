using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MonsterPoint : MonoBehaviour
{
    // 怪物有多少波
    public int maxWave;
    //每波怪物有多少只
    public int monsterNumOneWave;
    private int nowNeedNum;//当前还有多少只没有创建
    //怪物ID
    public List<int> monsterIDs;
    private int nowID;//当前波要创建什么ID的怪物
    //单只怪物创建间隔时间
    public float createOffsetTime;
    //波与波之间的间隔时间
    public float delayTime;
    //第一波怪物创建的间隔时间
    public float firstDelayTime;

    void Start()
    {
        Invoke("CreateWave", firstDelayTime);
        //记录出怪点和最大波数
        GameLevelMgr.Instance.AddMonsterPoint(this);
        GameLevelMgr.Instance.UpdateMaxNum(maxWave);
    }

    /// <summary>
    /// 开始创建一波的怪物
    /// </summary>
    private void CreateWave()
    {
        //随机ID值（怪物种类）
        nowID = monsterIDs[Random.Range(0, monsterIDs.Count)];
        //一波需要生成多少只
        nowNeedNum = monsterNumOneWave;
        //创建怪物
        CreateMonster();
        //减少波数
        --maxWave;
        GameLevelMgr.Instance.ChangeNowWaveNum(1);
    }

    private void CreateMonster()
    {
        //取出怪物数据
        MonsterInfo info = GameDataMgr.Instance.monsterInfoList[nowID - 1];
        GameObject obj = Instantiate(Resources.Load<GameObject>(info.res), transform.position, Quaternion.identity);
        //为怪物添加怪物脚本
        MonsterObject monsterObj = obj.AddComponent<MonsterObject>();
        monsterObj.InitInfo(info);
        --nowNeedNum;
        GameLevelMgr.Instance.AddMonster(monsterObj);
        if (nowNeedNum > 0)
        {
            Invoke("CreateMonster", createOffsetTime);
        }
        else
        {
            if (maxWave > 0)
            {
                Invoke("CreateWave", delayTime);
            }
        }
    }

    /// <summary>
    /// 出怪点是否出完怪物
    /// </summary>
    /// <returns></returns>
    public bool CheckOver()
    {
        return nowNeedNum == 0 && maxWave == 0;
    }
    
}
