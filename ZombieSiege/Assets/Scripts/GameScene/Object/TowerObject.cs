using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TowerObject : MonoBehaviour
{
    //用于旋转指向目标
    public Transform head;
    //开火点
    public Transform firePoint;
    //炮台旋转速度
    private float roundSpeed = 20;
    //炮台关联的数据
    private TowerInfo info;
    //当前要攻击的目标
    private MonsterObject targetObj;
    private Vector3 monsterPos;//记录怪物的具体位置（防止炮台是低头的）
    private List<MonsterObject> targetObjs;//群体塔的攻击范围目标
    //用于计时（攻击间隔时间）
    private float nowTime;



    public void InitInfo(TowerInfo info)
    {
        this.info = info;
    }

    private void Update()
    {
        //单体攻击逻辑
        if (info.atkType == 1)
        {
            //没有目标/目标死亡/超出范围
            if (targetObj == null|| targetObj.isDead||Vector3.Distance(targetObj.transform.position,transform.position)>info.atkRange)
            {
                targetObj = GameLevelMgr.Instance.FindMonster(this.transform.position, info.atkRange);
            }
            if (targetObj == null) return;//判空
            monsterPos = targetObj.transform.position;
            monsterPos.y = head.position.y;//防止低头
            head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(monsterPos - head.position), roundSpeed * Time.deltaTime);
            //如果距离怪物的直视角度小于5，并且cd已恢复
            if (Vector3.Angle(head.forward, monsterPos - head.position) < 5 && Time.time - nowTime >= info.offsetTime)
            {
                targetObj.Wound(info.atk);
                //音效
                GameDataMgr.Instance.PlayerSound("Music/Tower");
                //特效
                GameObject effObj = Instantiate(Resources.Load<GameObject>(info.eff), firePoint.transform.position,firePoint.rotation);
                Destroy(effObj, 0.2f);
                //更新cd
                nowTime = Time.time;
            }

        }
        else
        {
            targetObjs = GameLevelMgr.Instance.FindMonsters(transform.position, info.atkRange);
            if (targetObjs.Count>0&&Time.time - nowTime >= info.offsetTime)
            {
                for(int i=0;i<targetObjs.Count;i++)
                    targetObjs[i].Wound(info.atk);
                //音效(没有对应的音效，暂时不添加）
                //GameDataMgr.Instance.PlayerSound("Music/Tower");
                //特效
                GameObject effObj = Instantiate(Resources.Load<GameObject>(info.eff), firePoint.transform.position, firePoint.rotation);
                Destroy(effObj, 0.2f);
                //更新cd
                nowTime = Time.time;
            }
        }
    }
}
