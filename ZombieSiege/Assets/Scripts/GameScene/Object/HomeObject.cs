using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class HomeObject : MonoBehaviour
{
    private static HomeObject instance;
    public static HomeObject Instance => instance;

    private int hp;
    private int maxHp;
    private bool isDead;

    private void Awake()
    {
        if (instance == null)
            instance = this;
        else Destroy(gameObject);
    }
   
    void Start()
    {
        
    }

    public void Wound(int dmg)
    {
        if (isDead) return;
        hp -= dmg;
        if(hp<=0)
        {
            hp = 0;
            isDead = true;
            //游戏结束
            GameOverPanel panel = UIManager.Instance.ShowPanel<GameOverPanel>();
            //得到奖励的一半
            panel.InitInfo((int)(GameLevelMgr.Instance.player.money * 0.5f), false);
        }
        UpdateHp(hp, maxHp);
    }


    /// <summary>
    /// 对外提供更新血量的方法
    /// </summary>
    /// <param name="hp"></param>
    /// <param name="maxHp"></param>
    public void UpdateHp(int hp,int maxHp)
    {
        this.hp = hp;
        this.maxHp = maxHp;
        UIManager.Instance.GetPanel<GamePanel>().ChangeTowerHP(hp, maxHp);
    }
    private void OnDestroy()
    {
        instance = null;//去除野指针
    }
}
