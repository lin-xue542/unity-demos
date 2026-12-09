using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class MonsterObject : MonoBehaviour
{
    //动画
    private Animator animator;
    //位移：寻路组件
    private NavMeshAgent agent;
    //基础数据
    private MonsterInfo monsterInfo;
    private int hp;             //当前血量
    public bool isDead = false; //是否死亡
    private float frontTime;//记录上次攻击的时间
    //出生→移动→攻击 （受伤）→ 死亡
    //寻路组件  伤害检测（攻击）  初始化
    void Awake()
    {
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
    }

    public void InitInfo(MonsterInfo info)
    {
        monsterInfo = info;
        //状态机加载
        animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(info.animator);
        hp = info.hp;
        //加速度很大，这样展示的是匀速
        agent.speed = agent.acceleration = info.moveSpeed;
        agent.angularSpeed = info.roundSpeed;
    }

    public void Wound(int dmg)
    {
        if (isDead) return;
        hp -= dmg;
        animator.SetTrigger("Wound");
        if (hp <= 0)
        {
            //死亡
            Dead();
        }
        else
        {//播放受伤音效
            GameDataMgr.Instance.PlayerSound("Music/Wound");
        }
        
    }
    public void Dead()
    {
        isDead = true;
        //停止移动
        agent.isStopped = true;
        //播放死亡动画
        animator.SetBool("Dead", true);
        //播放死亡音效
        GameDataMgr.Instance.PlayerSound("Music/dead");
        //加钱--通过关卡管理类管理游戏中的对象，让它加钱
        GameLevelMgr.Instance.player.AddMoney(50);
    }
    /// <summary>
    /// 死亡动画播放完毕后，移除对象
    /// </summary>
    public void DeadEvent()
    {
        //由关卡管理器管理
        GameLevelMgr.Instance.RemoveMonster(this);
        Destroy(gameObject);
        //每次怪物死亡时，检测游戏是否胜利
        if(GameLevelMgr.Instance.CheckOver())
        {
            GameOverPanel panel = UIManager.Instance.ShowPanel<GameOverPanel>();
            panel.InitInfo(GameLevelMgr.Instance.player.money, true);
        }
    }

    /// <summary>
    /// 出生后移动方法
    /// </summary>
    public void BornOver()
    {
        //自动寻路至目标点
        agent.SetDestination(HomeObject.Instance.transform.position);
        animator.SetBool("Run", true);//播放跑步动画
    }

    private void Update()
    {
        if (isDead) return;
        //根据速度决定是否播放跑步动画
        animator.SetBool("Run", agent.velocity != Vector3.zero);
        //检测和目标点是否达到条件，就攻击
        if(Vector3.Distance(transform.position, HomeObject.Instance.transform.position)<5&&
            Time.time - frontTime >=monsterInfo.atkOffset)
        {
            frontTime = Time.time;
            animator.SetTrigger("Atk");
        }
    }
    //伤害检测
    public void AtkEvent()
    {
        Collider[] colliders = Physics.OverlapSphere(transform.position + this.transform.forward + transform.forward, 1<<LayerMask.NameToLayer("MainTower"));
        GameDataMgr.Instance.PlayerSound("Music/Eat");
        for (int i=0;i<colliders.Length;i++)
        {
            if (HomeObject.Instance.gameObject == colliders[i].gameObject)
            {
                HomeObject.Instance.Wound(monsterInfo.atk);
            }
        }
    }

}
