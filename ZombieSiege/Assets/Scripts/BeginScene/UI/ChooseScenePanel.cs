using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ChooseScenePanel : BasePanel
{
    public Button btnLeft;
    public Button btnRight;
    public Button btnStart;
    public Button btnBack;
    public Image imgScence;
    public Text txtInfo;

    //记录当前地图的索引和数据
    private int nowIndex;
    private SceneInfo nowSceneInfo;

    public override void Init()
    {
        btnLeft.onClick.AddListener(() =>
        {
            nowIndex = (nowIndex + 2) % 3;
            ChangeScene();
        });
        btnRight.onClick.AddListener(() =>
        {
            nowIndex = (nowIndex + 1) % 3;
            ChangeScene();
        });
        btnStart.onClick.AddListener(() =>
        {
            //隐藏面板
            UIManager.Instance.HidePanel<ChooseScenePanel>();
            //切换场景(异步加载）
           AsyncOperation ao =  SceneManager.LoadSceneAsync(nowSceneInfo.sceneName);
            ao.completed += (obj) =>
            {
                //关卡初始化
                GameLevelMgr.Instance.InitInfo();
            };
        });
        btnBack.onClick.AddListener(() =>
        {
            //返回上一个界面
            UIManager.Instance.HidePanel<ChooseScenePanel>();
            UIManager.Instance.ShowPanel<ChooseHeroPanel>();
        });
        ChangeScene();
    }
    /// <summary>
    /// 切换界面的场景信息
    /// </summary>
    private void ChangeScene()
    {
        nowSceneInfo = GameDataMgr.Instance.sceneInfoList[nowIndex];
        imgScence.sprite = Resources.Load<Sprite>(nowSceneInfo.imgRes);
        txtInfo.text = "名称:\n"+nowSceneInfo.name+"\n"+"描述:\n"+nowSceneInfo.tips;
    }
}
