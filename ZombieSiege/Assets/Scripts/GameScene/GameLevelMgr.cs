using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameLevelMgr 
{
    private static GameLevelMgr instance = new GameLevelMgr();
    public static GameLevelMgr Instance => instance;
    private GameLevelMgr() 
    {
        
    }
    //记录所有的出怪点
    private List<MonsterPoint> points = new List<MonsterPoint>();
    //记录当前还有多少波怪物
    private int nowWaveNum = 0;
    //记录一共有多少波怪物
    private int maxWaveNum = 0;
    //记录怪物列表
    private List<MonsterObject> monsterList = new List<MonsterObject>();
    public PlayerObject player;
    //切换场景后：游戏场景初始化
    public void InitInfo()
    {
        //显示游戏界面
        UIManager.Instance.ShowPanel<GamePanel>();
        //玩家的创建
        //获取之前记录的当前选中的玩家数据
        RoleInfo roleInfo = GameDataMgr.Instance.nowSelRole;
        //获取玩家出生点
        Transform heroPos = GameObject.Find("HeroBornPos").transform;
        //在出生点实例化角色
        GameObject heroObj = GameObject.Instantiate(Resources.Load<GameObject>(roleInfo.res),heroPos.position,heroPos.rotation);
        //对玩家对象初始化
        player = heroObj.GetComponent<PlayerObject>();
        player.InitPlayerInfo(roleInfo.atk, 200);//可以通过表格读取来设置关卡初始值，这里懒了，直接写数值
        //让摄像机跟随玩家
        Camera.main.GetComponent<CameraMove>().SetTarge(heroObj.transform);
        //初始化基地血量（懒了，直接设为默认值，后面自己加）
        HomeObject.Instance.UpdateHp(200, 200);
    }

    //判断游戏胜利/失败

    /// <summary>
    /// 用于记录出怪点的方法
    /// </summary>
    /// <param name="point"></param>
    public void AddMonsterPoint(MonsterPoint point)
    {
        points.Add(point);
    }

    /// <summary>
    /// 这里考虑了一会，应该是说出怪点开场把波数赋给管理器
    /// </summary>
    /// <param name="num"></param>
    public void UpdateMaxNum(int num)
    {
        maxWaveNum += num;
        nowWaveNum = maxWaveNum;
        UIManager.Instance.GetPanel<GamePanel>().ChangeWaveNum(nowWaveNum, maxWaveNum);
    }

    /// <summary>
    /// 当管理器波数减少时，实时更新
    /// </summary>
    /// <param name="num"></param>
    public void ChangeNowWaveNum(int num)
    {
        nowWaveNum -= num;
        UIManager.Instance.GetPanel<GamePanel>().ChangeWaveNum(nowWaveNum, maxWaveNum);
    }

    /// <summary>
    /// 记录怪物到怪物列表中
    /// </summary>
    /// <param name="obj"></param>
    public void AddMonster(MonsterObject obj)
    {
        monsterList.Add(obj);
    }
    /// <summary>
    /// 移出怪物列表中的指定怪物
    /// </summary>
    /// <param name="obj"></param>
    public void RemoveMonster(MonsterObject obj)
    {
        monsterList.Remove(obj);
    }

    /// <summary>
    /// 找到塔的合理攻击目标（单个）
    /// </summary>
    /// <param name="pos">塔的位置</param>
    /// <param name="Range">塔的攻击范围</param>
    /// <returns></returns>
    public MonsterObject FindMonster(Vector3 pos,float Range)
    {
        for(int i=0;i<monsterList.Count;i++)
        {
            if (!monsterList[i].isDead && Vector3.Distance(pos, monsterList[i].transform.position)<=Range)
            {
                return monsterList[i];
            }
        }
        return null;
    }
    
    /// <summary>
    /// 返回多个符合条件的目标
    /// </summary>
    /// <param name="pos">塔位置</param>
    /// <param name="Range">攻击范围</param>
    /// <returns></returns>
    public List<MonsterObject> FindMonsters(Vector3 pos, float Range)
    {
        List<MonsterObject> list = new List<MonsterObject>();
        for (int i = 0; i < monsterList.Count; i++)
        {
            if (!monsterList[i].isDead && Vector3.Distance(pos, monsterList[i].transform.position) <= Range)
            {
                list.Add(monsterList[i]);
            }
        }
        return list;
    }

    /// <summary>
    /// 检测是否胜利
    /// </summary>
    /// <returns></returns>
    public bool CheckOver()
    {
        for(int i = 0; i < points.Count; i++)
        {
            if (!points[i].CheckOver()) return false;
        }
        if (monsterList.Count > 0) return false;
        return true;
    }

    /// <summary>
    /// 清空关卡数据，避免影响下一次关卡
    /// </summary>
    public void ClearInfo()
    {
        points.Clear();
        monsterList.Clear();
        nowWaveNum = maxWaveNum = 0;
        player = null;
    }
}
