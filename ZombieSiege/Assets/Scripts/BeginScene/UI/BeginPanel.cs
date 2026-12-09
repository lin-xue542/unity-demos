using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BeginPanel : BasePanel
{
    public Button btnStart;
    public Button btnSetting;
    public Button btnAbout;
    public Button btnExit;

    public override void Init()
    {
        btnStart.onClick.AddListener(() =>
        {
            //隐藏自己，显示选角面板
            UIManager.Instance.HidePanel<BeginPanel>();
            Camera.main.GetComponent<CameraAnimator>().TurnLeft(() =>
            {
                //显示选角面板
                UIManager.Instance.ShowPanel<ChooseHeroPanel>();
            });
        });
        btnSetting.onClick.AddListener(() =>
        {
            //显示设置面板
            UIManager.Instance.ShowPanel<SettingPanel>();
        });
        btnAbout.onClick.AddListener(() =>
        {
            //显示信息面板
        });
        btnExit.onClick.AddListener(() =>
        {
            //退出游戏
            Application.Quit();//发布后才有用
        });
    }
}
