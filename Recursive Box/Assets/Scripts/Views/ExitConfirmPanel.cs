using System;
using UnityEngine;
using UnityEngine.UI;

//退出确认面板（游戏场景）：提示"是否要退出游戏，重新选关"。
//"继续游戏"= 关面板继续玩；"重新选关"= 通知 GameUIController 打开选关面板（自己同时关闭）。
//壳结构（场景建好）：根 → Dim + Panel → TitleText / ResumeButton / SelectButton
public class ExitConfirmPanel : PopPanel
{
    //请求打开选关面板（GameUIController 订阅路由；面板自己只管关自己）
    public event Action OnLevelSelectRequested;

    protected override void Awake()
    {
        base.Awake();
        transform.Find("Panel/ResumeButton").GetComponent<Button>().onClick.AddListener(Close);
        transform.Find("Panel/SelectButton").GetComponent<Button>().onClick.AddListener(GoLevelSelect);
    }

    private void GoLevelSelect()
    {
        OnLevelSelectRequested?.Invoke();
        Close();
    }
}
