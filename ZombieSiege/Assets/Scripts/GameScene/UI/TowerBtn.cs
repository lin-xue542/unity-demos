using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 组合控件：用于控制造塔相关UI更新逻辑
/// </summary>
public class TowerBtn : MonoBehaviour
{
    public Image imgPic;
    public Text txtTip;
    public Text txtMoney;


    /// <summary>
    /// 初始化方法
    /// </summary>
    /// <param name="id"></param>
    /// <param name="inputStr"></param>
    public void InitInfo(int id,string inputStr)
    {
        TowerInfo info = GameDataMgr.Instance.towerInfoList[id - 1];
        imgPic.sprite = Resources.Load<Sprite>(info.imgRes);
        txtMoney.text = "￥" + info.money;
        txtTip.text = inputStr;
        //老师写的如果钱不够，就不显示钱，我觉得不合适，即使修改也应该是改成显示红色字体、而不是显示不足
        if(info.money>GameLevelMgr.Instance.player.money)
        {
            txtMoney.text = "金钱不足";//虽然想改，但是等做完再自己修改。脑子有些跟不上，先尽快做完。
        }
    }
}
