using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerObject : MonoBehaviour
{
    /* 1.玩家属性初始化
     * 2.移动旋转，动作切换
     * 3.不同攻击处理实现
     * 4.钱的变化
    */
    //控制动作切换
    Animator animator;
    //玩家攻击力和钱
    private int atk;
    public int money;
    //旋转的速度
    private float roundSpeed = 50;
    //持枪对象的开火点
    public Transform gunPoint;

    void Start()
    {
        animator = gameObject.GetComponent<Animator>();
    }

    /// <summary>
    /// 初始化角色信息
    /// </summary>
    /// <param name="atk"></param>
    /// <param name="money"></param>
    public void InitPlayerInfo(int atk,int money)
    {
        this.atk = atk;
        this.money = money;
        UpdateMoney();

    }
    
    void Update()
    {
        //移动动作的变换（动作自带位移）
        animator.SetFloat("VSpeed", Input.GetAxis("Vertical"));
        animator.SetFloat("HSpeed", Input.GetAxis("Horizontal"));
        //旋转
        transform.Rotate(Vector3.up, Input.GetAxis("Mouse X") * roundSpeed * Time.deltaTime);
        if(Input.GetKeyDown(KeyCode.LeftShift))
        {
            animator.SetLayerWeight(1, 1);//设置蹲下层级（第二层）的权值改为1
        }else if(Input.GetKeyUp(KeyCode.LeftShift))
        {
            animator.SetLayerWeight(0, 1);//反之
        }
        if(Input.GetKeyDown(KeyCode.R))
        {
            animator.SetTrigger("Roll");
        }
        if(Input.GetMouseButtonDown(0))
        {
            animator.SetTrigger("Attack");
        }
    }

    /// <summary>
    /// 专门处理刀武器的伤害检测方法
    /// </summary>
    public void KnifeEvent()
    {
        //通过范围检测得到怪物层的所有碰撞器对象
       Collider[] colliders =  Physics.OverlapSphere(transform.position + transform.forward + transform.up, 1, 1 << LayerMask.NameToLayer("Monster"));

        GameDataMgr.Instance.PlayerSound("Music/Knife");
       for(int i=0;i<colliders.Length;i++)
        {
            //通过碰撞器对象，让怪物层的对象受到伤害
            MonsterObject monster =colliders[i].gameObject.GetComponent<MonsterObject>();
            if (monster != null&&!monster.isDead) { monster.Wound(this.atk); break; }
        }
    }

    public void ShootEvent()
    {
        //射线检测(由于枪在射击时，动作可能导致枪口上移，因此射线检测的方向改为玩家的正方向）
        RaycastHit[] hits =  Physics.RaycastAll(new Ray(gunPoint.position, transform.forward), 1000, 1 << LayerMask.NameToLayer("Monster"));
        GameDataMgr.Instance.PlayerSound("Music/Gun");
        for (int i=0;i<hits.Length;i++)
        {
            //得到对象，让其受伤
            MonsterObject monster = hits[i].collider.gameObject.GetComponent<MonsterObject>();
            if (monster != null&&!monster.isDead)
            {
                GameObject effObj = Instantiate(Resources.Load<GameObject>(GameDataMgr.Instance.nowSelRole.hitEff));
                effObj.transform.position = hits[i].point;
                effObj.transform.rotation = Quaternion.LookRotation(hits[i].normal);
                Destroy(effObj, 1);
                monster.Wound(this.atk);
                break;
            }
        }
    }


    public void UpdateMoney()
    {
        //更新界面显示
        UIManager.Instance.GetPanel<GamePanel>().ChangeMoneyNum(money);
    }

    /// <summary>
    /// 提供给外部加钱的方法
    /// </summary>
    /// <param name="money"></param>
    public void AddMoney(int money)
    {
        this.money += money;
        UpdateMoney();
    }
}
