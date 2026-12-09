using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class ChooseHeroPanel: BasePanel
{
    //有多少钱
    public Text txtMoney;
    //左右
    public Button btnLeft;
    public Button btnRight;
    //开始/返回
    public Button btnStart;
    public Button btnBack;
    //要购买的角色信息
    public Button btnUnlock;//按键
    public Text txtUnlock;//价格
    public Text txtName;//角色名
    //角色位置
    private Transform heroPos;
    //角色模型(预制体，角色数据，下标）
    private GameObject heroObj;
    private RoleInfo nowRoleData;
    private int nowIndex;

    public override void Init()
    {
        heroPos = GameObject.Find("HeroPos").transform;
        txtMoney.text = GameDataMgr.Instance.playerData.haveMoney.ToString();
        btnLeft.onClick.AddListener(() =>
        {
            nowIndex = (nowIndex + 5) % 6;//
            //模型更新
            ChangeHero();
        });
        btnRight.onClick.AddListener(() =>
        {
            nowIndex = (nowIndex + 1) % 6;//
            //模型更新
            ChangeHero();
        });
        btnStart.onClick.AddListener(() =>
        {
            //记录当前选择的角色
            GameDataMgr.Instance.nowSelRole = nowRoleData;
            UIManager.Instance.HidePanel<ChooseHeroPanel>();
            UIManager.Instance.ShowPanel<ChooseScenePanel>();
        });
        btnBack.onClick.AddListener(() =>
        {
            UIManager.Instance.HidePanel<ChooseHeroPanel>();
            Camera.main.GetComponent<CameraAnimator>().TurnRight(() =>
            {
                UIManager.Instance.ShowPanel<BeginPanel>();
            });
        });
        btnUnlock.onClick.AddListener(() =>
        {
            PlayerData data = GameDataMgr.Instance.playerData;
            if(data.haveMoney>=nowRoleData.lockMoney)//钱够就让买
            {
                data.haveMoney -= nowRoleData.lockMoney;
                //更新界面显示
                txtMoney.text = data.haveMoney.ToString();
                //记录购买的id
                data.buyHero.Add(nowRoleData.id);
                //保存数据
                GameDataMgr.Instance.SavePlayerdData();
                //更新按钮
                UpdateLockBtn();
                //显示提示面板
                UIManager.Instance.ShowPanel<TipPanel>().Changeinfo("购买成功");
            }
            else
            {
                //显示提示面板
                UIManager.Instance.ShowPanel<TipPanel>().Changeinfo("金钱不足");
            }

        });
        ChangeHero();//开场也需要显示一个模型
    }
    /// <summary>
    /// 根据下标，更新场景上显示的模型
    /// </summary>
    private void ChangeHero()
    {
        if (heroObj != null) {
            Destroy(heroObj);
            heroObj = null;
            }
        nowRoleData = GameDataMgr.Instance.roleInfoList[nowIndex];//取出对应角色数据
        //Debug.Log(nowRoleData.res);
        heroObj = Instantiate(Resources.Load<GameObject>(nowRoleData.res), heroPos.position, heroPos.rotation);
        //由于角色预制体存在PlayerObject脚本，这不是当前想要看到的，所以移除掉。
        Destroy(heroObj.GetComponent<PlayerObject>());
        txtName.text = nowRoleData.tips;
        //更新解锁按钮
        UpdateLockBtn();

    }
    private void UpdateLockBtn()
    {
        Debug.Log(nowRoleData.lockMoney);
        //如果该角色需要解锁&没有解锁  显示解锁按钮，隐藏开始按钮
        if (nowRoleData.lockMoney > 0 && !GameDataMgr.Instance.playerData.buyHero.Contains(nowRoleData.id))
        {
            btnUnlock.gameObject.SetActive(true);
            txtUnlock.text = "￥" + nowRoleData.lockMoney;
            //同时隐藏"开始"按钮
            btnStart.gameObject.SetActive(false);
        }
        else
        {
            //反着来
            btnUnlock.gameObject.SetActive(false);
            btnStart.gameObject.SetActive(true);
        }
    }
    public override void HideMe(UnityAction canllBack)
    {
        base.HideMe(canllBack);
        if(heroObj!=null)
        {
            DestroyImmediate(heroObj);
            heroObj = null;
        }
    }
}
